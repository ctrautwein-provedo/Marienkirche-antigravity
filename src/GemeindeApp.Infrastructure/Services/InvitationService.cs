using System.Security.Cryptography;
using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed class InvitationService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly EmailNotificationService _emailService;
    private readonly UserManager<ApplicationUser> _userManager;

    public InvitationService(
        IDbContextFactory<ApplicationDbContext> dbFactory,
        EmailNotificationService emailService,
        UserManager<ApplicationUser> userManager)
    {
        _dbFactory = dbFactory;
        _emailService = emailService;
        _userManager = userManager;
    }

    public async Task<(UserInvitation Invitation, OutboxEmail Email)> CreateInvitationAsync(
        string email,
        string assignedRole,
        int? targetGroupId,
        string invitedByUserId,
        bool isAdmin,
        string baseUrl,
        CancellationToken ct = default)
    {
        var normalizedEmail = email.Trim();
        if (string.IsNullOrWhiteSpace(normalizedEmail) || !normalizedEmail.Contains('@'))
        {
            throw new ArgumentException("Bitte eine gültige E-Mail-Adresse angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        string? groupName = null;
        if (targetGroupId.HasValue)
        {
            var group = await db.ParishGroups.FindAsync([targetGroupId.Value], ct)
                ?? throw new InvalidOperationException("Gruppe wurde nicht gefunden.");
            groupName = group.Name;

            if (!isAdmin)
            {
                var isLeader = await db.GroupMemberships.AnyAsync(
                    m => m.GroupId == targetGroupId.Value
                         && m.UserId == invitedByUserId
                         && m.Status == MembershipStatus.Active
                         && m.Role == GroupMemberRole.Leader,
                    ct);

                if (!isLeader)
                {
                    throw new UnauthorizedAccessException("Nur Admins oder Gruppenleiter dürfen in diese Gruppe einladen.");
                }
            }
        }
        else if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Nur Admins dürfen gemeindeweite Einladungen ohne Zielgruppe versenden.");
        }

        var roleToAssign = isAdmin && AppRoles.All.Contains(assignedRole)
            ? assignedRole
            : AppRoles.Benutzer;

        var inviter = await db.Users.FindAsync([invitedByUserId], ct);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

        var invitation = new UserInvitation
        {
            Email = normalizedEmail,
            Token = token,
            AssignedRole = roleToAssign,
            TargetGroupId = targetGroupId,
            InvitedByUserId = invitedByUserId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(14)
        };

        db.UserInvitations.Add(invitation);
        await db.SaveChangesAsync(ct);

        var inviteUrl = $"{baseUrl.TrimEnd('/')}/konto/einladung/{token}";
        var outbox = await _emailService.SendInvitationAsync(
            normalizedEmail,
            inviter?.DisplayName ?? "Kirchgemeinde",
            groupName,
            inviteUrl,
            ct);

        return (invitation, outbox);
    }

    public async Task<UserInvitation?> GetValidInvitationAsync(string token, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var inv = await db.UserInvitations
            .Include(i => i.TargetGroup)
            .Include(i => i.InvitedByUser)
            .FirstOrDefaultAsync(i => i.Token == token, ct);

        if (inv is null || inv.AcceptedAt.HasValue || inv.ExpiresAt < DateTime.UtcNow)
        {
            return null;
        }

        return inv;
    }

    public async Task<IReadOnlyList<UserInvitation>> GetAllInvitationsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.UserInvitations
            .Include(i => i.TargetGroup)
            .Include(i => i.InvitedByUser)
            .OrderByDescending(i => i.CreatedAt)
            .Take(100)
            .ToListAsync(ct);
    }

    public async Task<(bool Succeeded, string? ErrorMessage)> AcceptInvitationAsync(
        string token,
        string displayName,
        string password,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var inv = await db.UserInvitations.FirstOrDefaultAsync(i => i.Token == token, ct);
        if (inv is null || inv.AcceptedAt.HasValue || inv.ExpiresAt < DateTime.UtcNow)
        {
            return (false, "Dieser Einladungslink ist ungültig oder bereits abgelaufen.");
        }

        var existingUser = await _userManager.FindByEmailAsync(inv.Email);
        ApplicationUser user;

        if (existingUser is null)
        {
            user = new ApplicationUser
            {
                UserName = inv.Email,
                Email = inv.Email,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? inv.Email.Split('@')[0] : displayName.Trim(),
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            var createResult = await _userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                return (false, string.Join(" ", createResult.Errors.Select(e => e.Description)));
            }

            await _userManager.AddToRoleAsync(user, AppRoles.Benutzer);
            if (inv.AssignedRole != AppRoles.Benutzer && AppRoles.All.Contains(inv.AssignedRole))
            {
                await _userManager.AddToRoleAsync(user, inv.AssignedRole);
            }
        }
        else
        {
            user = existingUser;
            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                await _userManager.UpdateAsync(user);
            }
        }

        if (inv.TargetGroupId.HasValue)
        {
            var membership = await db.GroupMemberships
                .FirstOrDefaultAsync(m => m.GroupId == inv.TargetGroupId.Value && m.UserId == user.Id, ct);
            if (membership is null)
            {
                db.GroupMemberships.Add(new GroupMembership
                {
                    GroupId = inv.TargetGroupId.Value,
                    UserId = user.Id,
                    Role = GroupMemberRole.Member,
                    Status = MembershipStatus.Active,
                    JoinedAt = DateTime.UtcNow
                });
            }
            else
            {
                membership.Status = MembershipStatus.Active;
            }
        }

        inv.AcceptedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (true, null);
    }
}
