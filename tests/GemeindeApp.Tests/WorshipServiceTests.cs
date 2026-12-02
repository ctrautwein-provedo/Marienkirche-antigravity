using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Xunit;

namespace GemeindeApp.Tests;

public class WorshipServiceTests
{
    [Fact]
    public async Task OnlyAdminOrWorshipPlanner_CanCreateWorshipServices()
    {
        using var factory = new TestDbFactory();
        var mgr = new WorshipServiceManager(factory, new ParishLiveNotifier());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            mgr.CreateOrUpdateServiceAsync(
                null, "Test GD", "1. Advent", DateTime.Today.AddDays(3).AddHours(10), DateTime.Today.AddDays(3).AddHours(11),
                "Kirche", true, false, false, true, null, null, null, [], canPlanWorship: false));

        var created = await mgr.CreateOrUpdateServiceAsync(
            null, "Abendmahlsgottesdienst", "1. Advent", DateTime.Today.AddDays(3).AddHours(10), DateTime.Today.AddDays(3).AddHours(11),
            "St. Marien", hasCommunion: true, hasBaptism: true, isFamilyService: false, hasChurchCoffee: true,
            "Chorbegleitung", "Diakonie", null,
            [
                new WorshipAssignmentInput(ServiceRoleType.Pfarrperson, null, null, null, AllowSelfSignup: false, null),
                new WorshipAssignmentInput(ServiceRoleType.Lektor, null, null, null, AllowSelfSignup: true, null)
            ],
            canPlanWorship: true);

        Assert.True(created.HasCommunion);
        Assert.True(created.HasBaptism);
        Assert.Equal(2, created.Assignments.Count);
    }

    [Fact]
    public async Task Member_CanSelfSignupForOpenSlot_CannotOverwriteTakenSlot_AndDecliningReopensSlot()
    {
        using var factory = new TestDbFactory();
        var member1 = await factory.CreateUserAsync("u-m1", "m1@test.de", "Mitglied 1");
        var member2 = await factory.CreateUserAsync("u-m2", "m2@test.de", "Mitglied 2");
        var mgr = new WorshipServiceManager(factory, new ParishLiveNotifier());

        var ws = await mgr.CreateOrUpdateServiceAsync(
            null, "Sonntag", null, DateTime.Today.AddDays(4).AddHours(10), DateTime.Today.AddDays(4).AddHours(11),
            "Kirche", false, false, false, false, null, null, null,
            [
                new WorshipAssignmentInput(ServiceRoleType.Kirchner, null, null, null, AllowSelfSignup: true, null),
                new WorshipAssignmentInput(ServiceRoleType.Pfarrperson, null, null, null, AllowSelfSignup: false, null)
            ],
            canPlanWorship: true);

        var kirchnerSlot = ws.Assignments.First(a => a.RoleType == ServiceRoleType.Kirchner);
        var pastorSlot = ws.Assignments.First(a => a.RoleType == ServiceRoleType.Pfarrperson);

        // Cannot self-signup when AllowSelfSignup is false
        await Assert.ThrowsAsync<InvalidOperationException>(() => mgr.SelfSignupForSlotAsync(pastorSlot.Id, member1.Id));

        // Member 1 signs up for Kirchner
        await mgr.SelfSignupForSlotAsync(kirchnerSlot.Id, member1.Id);

        // Member 2 cannot overwrite Member 1
        await Assert.ThrowsAsync<InvalidOperationException>(() => mgr.SelfSignupForSlotAsync(kirchnerSlot.Id, member2.Id));

        // Member 1 declines -> slot reopens for Member 2
        await mgr.UpdateMyAssignmentStatusAsync(kirchnerSlot.Id, member1.Id, confirm: false);
        await mgr.SelfSignupForSlotAsync(kirchnerSlot.Id, member2.Id);

        var reloaded = await mgr.GetByIdAsync(ws.Id);
        var updatedSlot = reloaded!.Assignments.First(a => a.Id == kirchnerSlot.Id);
        Assert.Equal(member2.Id, updatedSlot.AssignedUserId);
        Assert.Equal(AssignmentStatus.Confirmed, updatedSlot.Status);
    }
}
