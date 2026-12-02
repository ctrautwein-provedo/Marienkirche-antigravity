using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GemeindeApp.Tests;

public class CmsServiceTests
{
    private static CmsService CreateCmsService(TestDbFactory factory)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var emailSvc = new EmailNotificationService(factory, config, NullLogger<EmailNotificationService>.Instance);
        return new CmsService(factory, emailSvc, new ParishLiveNotifier());
    }

    [Fact]
    public async Task GetVisibleNewsAsync_ExcludesExpiredAndDraftItems()
    {
        using var factory = new TestDbFactory();
        var cms = CreateCmsService(factory);
        var now = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

        await cms.SaveNewsAsync(
            null, "Aktive Adventsmeldung", "Aktiv", "Inhalt", null, "konzerte-und-musik", "Kantor",
            now.AddDays(-2), now.AddDays(5), isPinned: false, isPublished: true, canEditCms: true);

        await cms.SaveNewsAsync(
            null, "Abgelaufenes Konzert", "Vorbei", "Inhalt", null, "konzerte-und-musik", "Kantor",
            now.AddDays(-10), now.AddDays(-1), isPinned: false, isPublished: true, canEditCms: true);

        await cms.SaveNewsAsync(
            null, "Unveröffentlichter Entwurf", "Entwurf", "Inhalt", null, null, "Pfarramt",
            now.AddDays(-1), null, isPinned: false, isPublished: false, canEditCms: true);

        var visible = await cms.GetVisibleNewsAsync(nowUtc: now);

        var single = Assert.Single(visible);
        Assert.Equal("Aktive Adventsmeldung", single.Title);
    }

    [Fact]
    public async Task GetPageBySlugAsync_RespectsPublishedState_AndEnforcesEditorPermission()
    {
        using var factory = new TestDbFactory();
        var editor = await factory.CreateUserAsync("u-red", "red@test.de", "Redakteur");
        var cms = CreateCmsService(factory);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            cms.SavePageAsync(
                null, "Entwurf", "Geheime Seite", null, null, null, null, "📄",
                null, null, null, null, null, false, 1, false, editor.Id, canEditCms: false));

        var draft = await cms.SavePageAsync(
            null, "Jubelkonfirmation", "Jubelkonfirmation 2027", "Sub", null, null, null, "🕊️",
            null, null, null, null, null, false, 1, isPublished: false, editor.Id, canEditCms: true);

        Assert.Null(await cms.GetPageBySlugAsync(draft.Slug, includeDrafts: false));
        Assert.NotNull(await cms.GetPageBySlugAsync(draft.Slug, includeDrafts: true));
    }

    [Fact]
    public async Task GetPublicWorshipPreviewAsync_IncludesPastorAndMusic_ExcludesInternalHelpers()
    {
        using var factory = new TestDbFactory();
        var pastor = await factory.CreateUserAsync("u-pastor", "pastor@test.de", "Pfarrerin Kaltofen");
        var kirchner = await factory.CreateUserAsync("u-kirchner", "kirchner@test.de", "Geheimer Kirchnername");
        var lektor = await factory.CreateUserAsync("u-lektor", "lektor@test.de", "Geheimer Lektorname");

        var notifier = new ParishLiveNotifier();
        var groupSvc = new GroupService(factory, notifier);
        var posaunen = await groupSvc.CreateGroupAsync("Posaunenchor Stötteritz", "Musik", GroupCategory.Musik, GroupJoinMode.RequestToJoin, null, null, pastor.Id, isAdmin: true);

        var worshipMgr = new WorshipServiceManager(factory, notifier);
        await worshipMgr.CreateOrUpdateServiceAsync(
            null,
            "Kirchweih-Gottesdienst",
            "3. Advent",
            DateTime.Today.AddDays(2).AddHours(10),
            DateTime.Today.AddDays(2).AddHours(11),
            "Marienkirche",
            hasCommunion: true,
            hasBaptism: false,
            isFamilyService: false,
            hasChurchCoffee: true,
            null,
            null,
            null,
            [
                new WorshipAssignmentInput(ServiceRoleType.Pfarrperson, null, pastor.Id, null, false, null),
                new WorshipAssignmentInput(ServiceRoleType.Musik, null, null, posaunen.Id, false, null),
                new WorshipAssignmentInput(ServiceRoleType.Kirchner, null, kirchner.Id, null, true, null),
                new WorshipAssignmentInput(ServiceRoleType.Lektor, null, lektor.Id, null, true, null)
            ],
            canPlanWorship: true);

        var cms = CreateCmsService(factory);
        var preview = await cms.GetPublicWorshipPreviewAsync(5);

        var dto = Assert.Single(preview);
        Assert.Equal("Pfarrerin Kaltofen", dto.PastorName);
        Assert.Equal("Posaunenchor Stötteritz", dto.MusicName);
        Assert.Contains("Abendmahl", dto.Badges);
    }

    [Fact]
    public async Task NewsletterDoubleOptIn_SubscribesAndConfirmsViaToken()
    {
        using var factory = new TestDbFactory();
        var cms = CreateCmsService(factory);

        var (sub, outbox) = await cms.SubscribeNewsletterAsync("leserin@beispiel.de", "https://marienkirche.fly.dev");
        Assert.Null(sub.ConfirmedAtUtc);
        Assert.Contains(sub.ConfirmationToken, outbox.ActionUrl);

        var (_, confirmedBefore) = await cms.GetSubscriberStatsAsync(canEditCms: true);
        Assert.Equal(0, confirmedBefore);

        var ok = await cms.ConfirmNewsletterSubscriptionAsync(sub.ConfirmationToken);
        Assert.True(ok);

        var (total, confirmedAfter) = await cms.GetSubscriberStatsAsync(canEditCms: true);
        Assert.Equal(1, total);
        Assert.Equal(1, confirmedAfter);
    }
}
