using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GemeindeApp.Tests;

public class InvitationServiceTests
{
    private static EmailNotificationService CreateEmailService(TestDbFactory factory)
        => new(factory, new ConfigurationBuilder().Build(), NullLogger<EmailNotificationService>.Instance);

    private static UserManager<ApplicationUser> CreateRealUserManager(ApplicationDbContext db)
    {
        var store = new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db);
        var options = Options.Create(new IdentityOptions
        {
            Password = new PasswordOptions
            {
                RequiredLength = 8,
                RequireDigit = true,
                RequireLowercase = true,
                RequireUppercase = true,
                RequireNonAlphanumeric = false
            }
        });
        return new UserManager<ApplicationUser>(
            store,
            options,
            new PasswordHasher<ApplicationUser>(),
            [new UserValidator<ApplicationUser>()],
            [new PasswordValidator<ApplicationUser>()],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            services: null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);
    }

    [Fact]
    public async Task CreateInvitation_EnforcesAdminAndGroupLeaderPermissions_AndPreventsPrivilegeEscalation()
    {
        using var factory = new TestDbFactory();
        var admin = await factory.CreateUserAsync("u-inv-admin", "admin@test.de", "Admin");
        var leader = await factory.CreateUserAsync("u-inv-leader", "leader@test.de", "Chorleiter");
        var member = await factory.CreateUserAsync("u-inv-member", "member@test.de", "Mitglied");

        int groupId;
        await using (var db = await factory.CreateDbContextAsync())
        {
            var group = new ParishGroup { Name = "Kirchenchor", Description = "Chor" };
            db.ParishGroups.Add(group);
            await db.SaveChangesAsync();
            groupId = group.Id;

            db.GroupMemberships.Add(new GroupMembership
            {
                GroupId = groupId,
                UserId = leader.Id,
                Role = GroupMemberRole.Leader,
                Status = MembershipStatus.Active
            });
            await db.SaveChangesAsync();
        }

        await using var umDb = await factory.CreateDbContextAsync();
        var svc = new InvitationService(factory, CreateEmailService(factory), CreateRealUserManager(umDb));

        // Regular member cannot invite parish-wide or into a group
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.CreateInvitationAsync("neu@test.de", AppRoles.Benutzer, null, member.Id, isAdmin: false, "https://kirche.test"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.CreateInvitationAsync("neu@test.de", AppRoles.Benutzer, groupId, member.Id, isAdmin: false, "https://kirche.test"));

        // Invalid email rejected
        await Assert.ThrowsAsync<ArgumentException>(() =>
            svc.CreateInvitationAsync("keine-email", AppRoles.Benutzer, null, admin.Id, isAdmin: true, "https://kirche.test"));

        // Group leader can invite into own group, but trying to assign Admin role is downgraded to Benutzer
        var (leaderInvite, leaderEmail) = await svc.CreateInvitationAsync(
            "sanger@test.de",
            AppRoles.Admin,
            groupId,
            leader.Id,
            isAdmin: false,
            "https://kirche.test");

        Assert.Equal(AppRoles.Benutzer, leaderInvite.AssignedRole);
        Assert.Equal(groupId, leaderInvite.TargetGroupId);
        Assert.Equal("sanger@test.de", leaderEmail.ToEmail);
        Assert.Contains(leaderInvite.Token, leaderEmail.ActionUrl);

        // Admin can invite parish-wide with elevated role
        var (adminInvite, _) = await svc.CreateInvitationAsync(
            "kv@test.de",
            AppRoles.Kirchenvorstand,
            null,
            admin.Id,
            isAdmin: true,
            "https://kirche.test");

        Assert.Equal(AppRoles.Kirchenvorstand, adminInvite.AssignedRole);
        Assert.NotNull(await svc.GetValidInvitationAsync(adminInvite.Token));
    }

    [Fact]
    public async Task AcceptInvitation_CreatesUserAssignsRolesAndGroup_AndRejectsReuseOrExpiredToken()
    {
        using var factory = new TestDbFactory();
        var admin = await factory.CreateUserAsync("u-acc-admin", "admin@test.de", "Admin");

        int groupId;
        await using (var db = await factory.CreateDbContextAsync())
        {
            foreach (var role in AppRoles.All)
            {
                db.Roles.Add(new IdentityRole(role) { NormalizedName = role.ToUpperInvariant() });
            }
            var group = new ParishGroup { Name = "Jugendkreis", Description = "Jugend" };
            db.ParishGroups.Add(group);
            await db.SaveChangesAsync();
            groupId = group.Id;
        }

        await using var umDb = await factory.CreateDbContextAsync();
        using var userManager = CreateRealUserManager(umDb);
        var svc = new InvitationService(factory, CreateEmailService(factory), userManager);

        var (inv, _) = await svc.CreateInvitationAsync(
            "neue.person@test.de",
            AppRoles.Redakteur,
            groupId,
            admin.Id,
            isAdmin: true,
            "https://kirche.test");

        // Accept invitation -> creates user, assigns Benutzer + Redakteur, adds active group membership
        var (succeeded, error) = await svc.AcceptInvitationAsync(inv.Token, "Hannah Neu", "StarkesPW123");
        Assert.True(succeeded, error);

        var createdUser = await userManager.FindByEmailAsync("neue.person@test.de");
        Assert.NotNull(createdUser);
        Assert.True(createdUser!.EmailConfirmed);
        Assert.True(await userManager.IsInRoleAsync(createdUser, AppRoles.Benutzer));
        Assert.True(await userManager.IsInRoleAsync(createdUser, AppRoles.Redakteur));

        await using (var verifyDb = await factory.CreateDbContextAsync())
        {
            var isMember = await verifyDb.GroupMemberships.AnyAsync(
                m => m.GroupId == groupId && m.UserId == createdUser.Id && m.Status == MembershipStatus.Active);
            Assert.True(isMember);
        }

        // Token is now single-use -> second lookup & accept must fail
        Assert.Null(await svc.GetValidInvitationAsync(inv.Token));
        var (reuseOk, _) = await svc.AcceptInvitationAsync(inv.Token, "Hacker", "StarkesPW123");
        Assert.False(reuseOk);

        // Expired token is rejected
        var (expInv, _) = await svc.CreateInvitationAsync("alt@test.de", AppRoles.Benutzer, null, admin.Id, isAdmin: true, "https://kirche.test");
        await using (var expDb = await factory.CreateDbContextAsync())
        {
            var entity = await expDb.UserInvitations.FirstAsync(i => i.Id == expInv.Id);
            entity.ExpiresAt = DateTime.UtcNow.AddDays(-1);
            await expDb.SaveChangesAsync();
        }
        Assert.Null(await svc.GetValidInvitationAsync(expInv.Token));
        var (expOk, _) = await svc.AcceptInvitationAsync(expInv.Token, "Alt", "StarkesPW123");
        Assert.False(expOk);
    }
}
