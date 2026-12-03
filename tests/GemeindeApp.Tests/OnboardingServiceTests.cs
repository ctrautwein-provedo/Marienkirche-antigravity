using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Services;
using Xunit;

namespace GemeindeApp.Tests;

public class OnboardingServiceTests
{
    [Fact]
    public void CatalogFiltersTopicsByRoleCapabilities()
    {
        var memberTopics = OnboardingCatalog.GetTopicsFor(OnboardingCapabilities.MemberOnly);
        Assert.Equal(8, memberTopics.Count);
        Assert.DoesNotContain(memberTopics, t => t.Key == "kirchenvorstand");
        Assert.DoesNotContain(memberTopics, t => t.Key == "cms");
        Assert.DoesNotContain(memberTopics, t => t.Key == "admin");

        var kvTopics = OnboardingCatalog.GetTopicsFor(new OnboardingCapabilities(false, false, false, true));
        Assert.Equal(9, kvTopics.Count);
        Assert.Contains(kvTopics, t => t.Key == "kirchenvorstand");

        var adminTopics = OnboardingCatalog.GetTopicsFor(new OnboardingCapabilities(true, true, true, true));
        Assert.Equal(12, adminTopics.Count);
    }

    [Fact]
    public async Task PauseAndResumeReturnsExactTopicAndStep_AndBannerCanBeHidden()
    {
        using var factory = new TestDbFactory();
        var user = await factory.CreateUserAsync("u-onb-1", "onb1@test.de", "Maria");
        var svc = new OnboardingService(factory);
        var cap = OnboardingCapabilities.MemberOnly;

        // First login shows welcome
        var initial = await svc.GetOverviewAsync(user.Id, cap);
        Assert.True(initial.ShouldShowWelcome);
        Assert.False(initial.ShouldShowResumeBanner);

        // Start tour, complete first topic, advance to "gruppen" step 1, then pause
        await svc.StartFullTourAsync(user.Id, cap);
        await svc.SaveStepAsync(user.Id, "gottesdienste", 0, markCompletedTopicKey: "portal-home");
        await svc.SaveStepAsync(user.Id, "gruppen", 1, markCompletedTopicKey: "gottesdienste");
        await svc.PauseAsync(user.Id, "gruppen", 1);

        var paused = await svc.GetOverviewAsync(user.Id, cap);
        Assert.Equal(OnboardingStatus.Paused, paused.Status);
        Assert.True(paused.ShouldShowResumeBanner);
        Assert.Equal(2, paused.CompletedCount);
        Assert.NotNull(paused.ResumePosition);
        Assert.Equal("gruppen", paused.ResumePosition!.Topic.Key);
        Assert.Equal(1, paused.ResumePosition.StepIndex);

        // Hiding the banner keeps the exact paused position for /hilfe
        await svc.HideResumeBannerAsync(user.Id);
        var hiddenBanner = await svc.GetOverviewAsync(user.Id, cap);
        Assert.False(hiddenBanner.ShouldShowResumeBanner);
        Assert.Equal("gruppen", hiddenBanner.ResumePosition!.Topic.Key);
        Assert.Equal(1, hiddenBanner.ResumePosition.StepIndex);

        // Resume restores exact position
        var resumed = await svc.ResumeAsync(user.Id, cap);
        Assert.NotNull(resumed);
        Assert.Equal("gruppen", resumed!.Topic.Key);
        Assert.Equal(1, resumed.StepIndex);
    }

    [Fact]
    public async Task CompletingSingleTopicPreservesProgress_AndNewRoleAppearsAsNew()
    {
        using var factory = new TestDbFactory();
        var user = await factory.CreateUserAsync("u-onb-2", "onb2@test.de", "Tobias");
        var svc = new OnboardingService(factory);
        var memberCap = OnboardingCapabilities.MemberOnly;

        // Complete all 8 base topics individually
        foreach (var topic in OnboardingCatalog.GetTopicsFor(memberCap))
        {
            await svc.CompleteTopicAsync(user.Id, topic.Key, memberCap);
        }

        var doneMember = await svc.GetOverviewAsync(user.Id, memberCap);
        Assert.Equal(OnboardingStatus.Completed, doneMember.Status);
        Assert.Equal(8, doneMember.CompletedCount);
        Assert.False(doneMember.HasUncompletedTopics);

        // Later, user receives Kirchenvorstand role: previous 8 stay done, KV topic appears as New
        var kvCap = new OnboardingCapabilities(false, false, false, true);
        var upgraded = await svc.GetOverviewAsync(user.Id, kvCap);
        Assert.Equal(8, upgraded.CompletedCount);
        Assert.Equal(9, upgraded.TotalCount);
        Assert.True(upgraded.HasUncompletedTopics);

        var kvTopic = Assert.Single(upgraded.Topics, t => t.Topic.Key == "kirchenvorstand");
        Assert.False(kvTopic.IsCompleted);
        Assert.True(kvTopic.IsNew);
    }

    [Fact]
    public async Task ResumeFallsBackSafelyWhenSavedRoleTopicIsNoLongerAccessible()
    {
        using var factory = new TestDbFactory();
        var user = await factory.CreateUserAsync("u-onb-3", "onb3@test.de", "Klara");
        var svc = new OnboardingService(factory);

        // User pauses on CMS topic
        await svc.PauseAsync(user.Id, "cms", 1);

        // Later CMS role is revoked -> ResumeAsync falls back to first open allowed topic
        var resumed = await svc.ResumeAsync(user.Id, OnboardingCapabilities.MemberOnly);
        Assert.NotNull(resumed);
        Assert.Equal("portal-home", resumed!.Topic.Key);
        Assert.Equal(0, resumed.StepIndex);
    }

    [Fact]
    public async Task OnboardingSchemaUpgraderIsIdempotent()
    {
        using var factory = new TestDbFactory();
        await using var db = await factory.CreateDbContextAsync();

        await OnboardingSchemaUpgrader.EnsureSchemaAsync(db);
        await OnboardingSchemaUpgrader.EnsureSchemaAsync(db);

        Assert.True(await db.Database.CanConnectAsync());
    }
}
