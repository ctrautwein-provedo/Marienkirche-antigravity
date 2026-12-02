using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GemeindeApp.Tests;

public class GroupServiceTests
{
    [Fact]
    public async Task JoinGroup_WithNonExistentUserId_FailsForeignKeyConstraint_WhileValidUserSucceeds()
    {
        using var factory = new TestDbFactory();
        var leader = await factory.CreateUserAsync("u-leader", "leader@test.de", "Leitung");
        var member = await factory.CreateUserAsync("u-member", "member@test.de", "Mitglied");

        var svc = new GroupService(factory, new ParishLiveNotifier());
        var group = await svc.CreateGroupAsync("Kurrende", "Kinderchor", GroupCategory.Musik, GroupJoinMode.Open, null, null, leader.Id, isAdmin: true);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            svc.JoinOrRequestGroupAsync(group.Id, "stale-nonexistent-user-id"));

        var status = await svc.JoinOrRequestGroupAsync(group.Id, member.Id);
        Assert.Equal(MembershipStatus.Active, status);
    }

    [Fact]
    public async Task OpenGroup_JoinBecomesImmediatelyActive_ClosedGroup_JoinBecomesPendingAndRequiresLeaderApproval()
    {
        using var factory = new TestDbFactory();
        var leader = await factory.CreateUserAsync("u-leader", "leader@test.de", "Leitung");
        var member = await factory.CreateUserAsync("u-member", "member@test.de", "Mitglied");

        var svc = new GroupService(factory, new ParishLiveNotifier());
        var openGroup = await svc.CreateGroupAsync("Nachhaltigkeit", "Offen", GroupCategory.Ausschuss, GroupJoinMode.Open, null, null, leader.Id, isAdmin: true);
        var closedGroup = await svc.CreateGroupAsync("Posaunenchor", "Geschlossen", GroupCategory.Musik, GroupJoinMode.RequestToJoin, null, null, leader.Id, isAdmin: true);

        var openStatus = await svc.JoinOrRequestGroupAsync(openGroup.Id, member.Id);
        var closedStatus = await svc.JoinOrRequestGroupAsync(closedGroup.Id, member.Id);

        Assert.Equal(MembershipStatus.Active, openStatus);
        Assert.Equal(MembershipStatus.Pending, closedStatus);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.ApproveMembershipAsync(closedGroup.Id, member.Id, actorUserId: member.Id, isAdmin: false));

        await svc.ApproveMembershipAsync(closedGroup.Id, member.Id, actorUserId: leader.Id, isAdmin: false);
        Assert.True(await svc.IsActiveMemberOrAdminAsync(closedGroup.Id, member.Id, isAdmin: false));
    }

    [Fact]
    public async Task InviteOnlyGroup_BlocksJoinRequests_ButAllowsLeaderToAddDirectly()
    {
        using var factory = new TestDbFactory();
        var leader = await factory.CreateUserAsync("u-leader", "leader@test.de", "Leitung");
        var outsider = await factory.CreateUserAsync("u-outsider", "outsider@test.de", "Interessent");

        var svc = new GroupService(factory, new ParishLiveNotifier());
        var inviteGroup = await svc.CreateGroupAsync("Blockflötenquartett", "Nur auf Einladung", GroupCategory.Musik, GroupJoinMode.InviteOnly, null, null, leader.Id, isAdmin: true);

        Assert.False(inviteGroup.IsOpen);
        Assert.Equal(GroupJoinMode.InviteOnly, inviteGroup.JoinMode);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.JoinOrRequestGroupAsync(inviteGroup.Id, outsider.Id));

        // No pending membership was created
        var details = await svc.GetGroupDetailsAsync(inviteGroup.Id);
        Assert.DoesNotContain(details!.Memberships, m => m.UserId == outsider.Id);

        // Leader can still add members directly (invite)
        await svc.AddMemberDirectlyAsync(inviteGroup.Id, outsider.Id, GroupMemberRole.Member, leader.Id, isAdmin: false);
        Assert.True(await svc.IsActiveMemberOrAdminAsync(inviteGroup.Id, outsider.Id, isAdmin: false));
    }

    [Fact]
    public async Task MultipleLeaders_CanCoManageGroup_AndLastLeaderCannotBeDemotedByNonAdmin()
    {
        using var factory = new TestDbFactory();
        var leader1 = await factory.CreateUserAsync("u-l1", "l1@test.de", "Leitung 1");
        var leader2 = await factory.CreateUserAsync("u-l2", "l2@test.de", "Leitung 2");
        var svc = new GroupService(factory, new ParishLiveNotifier());

        var band = await svc.CreateGroupAsync("Gemeindeband", "Musik", GroupCategory.Musik, GroupJoinMode.RequestToJoin, null, null, leader1.Id, isAdmin: true);
        await svc.AddMemberDirectlyAsync(band.Id, leader2.Id, GroupMemberRole.Leader, actorUserId: leader1.Id, isAdmin: false);

        Assert.True(await svc.IsGroupLeaderOrAdminAsync(band.Id, leader2.Id, isAdmin: false));

        // Second leader can demote first leader while second remains leader
        await svc.SetMemberRoleAsync(band.Id, leader1.Id, GroupMemberRole.Member, actorUserId: leader2.Id, isAdmin: false);

        // Last remaining leader cannot demote themselves without Admin
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.SetMemberRoleAsync(band.Id, leader2.Id, GroupMemberRole.Member, actorUserId: leader2.Id, isAdmin: false));
    }
}
