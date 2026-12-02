using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GemeindeApp.Tests;

public class KirchenvorstandTests
{
    [Fact]
    public async Task KirchenvorstandWiki_IsIsolatedFromRegularMembers_AndAccessibleToKvMembers()
    {
        using var factory = new TestDbFactory();
        var notifier = new ParishLiveNotifier();
        var kvUser = await factory.CreateUserAsync("u-kv", "kv@test.de", "Sabine Hoffmann");
        var regularUser = await factory.CreateUserAsync("u-reg", "member@test.de", "Lukas Becker");

        var wikiSvc = new WikiService(factory, notifier);

        var publicPage = await wikiSvc.CreatePageAsync(
            "Gemeindefest", "Feste", "Alle willkommen", null, enableBuffetList: false, null, regularUser.Id, isAdmin: false);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            wikiSvc.CreatePageAsync(
                "Geheime Vorlage", "Kirchenvorstand", "Vertraulich", null, enableBuffetList: false, null,
                regularUser.Id, isAdmin: false, isKirchenvorstandOnly: true, canAccessKirchenvorstand: false));

        var kvPage = await wikiSvc.CreatePageAsync(
            "Geschäftsordnung KV", "Kirchenvorstand", "Nur für KV", null, enableBuffetList: false, null,
            kvUser.Id, isAdmin: false, isKirchenvorstandOnly: true, canAccessKirchenvorstand: true);

        var regularVisible = await wikiSvc.GetAccessiblePagesAsync(regularUser.Id, isAdmin: false, canAccessKirchenvorstand: false);
        Assert.Contains(regularVisible, p => p.Id == publicPage.Id);
        Assert.DoesNotContain(regularVisible, p => p.Id == kvPage.Id);

        var kvVisible = await wikiSvc.GetAccessiblePagesAsync(kvUser.Id, isAdmin: false, canAccessKirchenvorstand: true);
        Assert.Contains(kvVisible, p => p.Id == kvPage.Id);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            wikiSvc.GetPageBySlugAsync(kvPage.Slug, regularUser.Id, isAdmin: false, canAccessKirchenvorstand: false));

        var loadedByKv = await wikiSvc.GetPageBySlugAsync(kvPage.Slug, kvUser.Id, isAdmin: false, canAccessKirchenvorstand: true);
        Assert.NotNull(loadedByKv);
        Assert.True(loadedByKv!.IsKirchenvorstandOnly);
    }

    [Fact]
    public async Task CouncilMeetings_TasksProtokollantAndAndacht_SupportSelfSignupReleaseAndPreventDoubleClaim()
    {
        using var factory = new TestDbFactory();
        var notifier = new ParishLiveNotifier();
        var kv1 = await factory.CreateUserAsync("u-kv1", "kv1@test.de", "Sabine");
        var kv2 = await factory.CreateUserAsync("u-kv2", "kv2@test.de", "Friederike");
        var outsider = await factory.CreateUserAsync("u-out", "out@test.de", "Gast");

        var councilSvc = new CouncilService(factory, notifier);

        var meeting = await councilSvc.CreateOrUpdateMeetingAsync(
            null,
            "KV-Sitzung Januar",
            new DateTime(2027, 1, 14, 19, 0, 0),
            new DateTime(2027, 1, 14, 21, 0, 0),
            "Pfarrhaus",
            "1. Andacht\n2. Beschlüsse",
            null,
            null,
            null,
            null,
            kv1.Id,
            canAccessKirchenvorstand: true);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            councilSvc.GetAllMeetingsAsync(canAccessKirchenvorstand: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            councilSvc.ClaimTaskAsync(meeting.Id, CouncilTaskType.Protokollant, outsider.Id, canAccessKirchenvorstand: false));

        await councilSvc.ClaimTaskAsync(meeting.Id, CouncilTaskType.Protokollant, kv1.Id, canAccessKirchenvorstand: true);
        await councilSvc.ClaimTaskAsync(meeting.Id, CouncilTaskType.Andacht, kv2.Id, canAccessKirchenvorstand: true);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            councilSvc.ClaimTaskAsync(meeting.Id, CouncilTaskType.Protokollant, kv2.Id, canAccessKirchenvorstand: true));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            councilSvc.ReleaseTaskAsync(meeting.Id, CouncilTaskType.Protokollant, kv2.Id, isAdmin: false, canAccessKirchenvorstand: true));

        await councilSvc.ReleaseTaskAsync(meeting.Id, CouncilTaskType.Protokollant, kv1.Id, isAdmin: false, canAccessKirchenvorstand: true);
        await councilSvc.ClaimTaskAsync(meeting.Id, CouncilTaskType.Protokollant, kv2.Id, canAccessKirchenvorstand: true);

        var loaded = await councilSvc.GetMeetingByIdAsync(meeting.Id, canAccessKirchenvorstand: true);
        Assert.Equal(kv2.Id, loaded!.MinuteTakerUserId);
        Assert.Equal(kv2.Id, loaded.DevotionUserId);
    }

    [Fact]
    public async Task CouncilProtocol_DraftRevisionsApprovalAndReopenWorkflow_WorksEndToEnd()
    {
        using var factory = new TestDbFactory();
        var notifier = new ParishLiveNotifier();
        var kv = await factory.CreateUserAsync("u-kv", "kv@test.de", "Sabine Hoffmann");
        var councilSvc = new CouncilService(factory, notifier);

        var meeting = await councilSvc.CreateOrUpdateMeetingAsync(
            null,
            "KV-Sitzung März",
            new DateTime(2027, 3, 4, 19, 0, 0),
            new DateTime(2027, 3, 4, 21, 0, 0),
            "Pfarrhaus",
            "1. Haushalt\n2. Orgel",
            null,
            kv.Id,
            kv.Id,
            "Psalm 121",
            kv.Id,
            canAccessKirchenvorstand: true);

        await councilSvc.CreateDraftFromAgendaAsync(meeting.Id, kv.Id, canAccessKirchenvorstand: true);
        await councilSvc.SaveDraftProtocolAsync(meeting.Id, "Entwurf Stand 1", "Erste Fassung", kv.Id, canAccessKirchenvorstand: true);
        await councilSvc.SaveDraftProtocolAsync(meeting.Id, "Entwurf Stand 2", "Zweite Fassung", kv.Id, canAccessKirchenvorstand: true);

        var withRevisions = await councilSvc.GetMeetingByIdAsync(meeting.Id, canAccessKirchenvorstand: true);
        Assert.Equal(CouncilProtocolStatus.Draft, withRevisions!.ProtocolStatus);
        Assert.Equal(3, withRevisions.ProtocolRevisions.Count);

        var firstRevision = withRevisions.ProtocolRevisions.First(r => r.Summary == "Erste Fassung");
        await councilSvc.RestoreDraftRevisionAsync(firstRevision.Id, kv.Id, canAccessKirchenvorstand: true);

        var restored = await councilSvc.GetMeetingByIdAsync(meeting.Id, canAccessKirchenvorstand: true);
        Assert.Equal("Entwurf Stand 1", restored!.DraftProtocolMarkdown);

        await councilSvc.ApproveProtocolAsync(
            meeting.Id,
            new DateOnly(2027, 4, 1),
            "KV-2027-03",
            "Einstimmig abgenommen",
            null,
            null,
            kv.Id,
            canAccessKirchenvorstand: true);

        var approvedList = await councilSvc.GetApprovedProtocolsAsync(canAccessKirchenvorstand: true);
        var approved = Assert.Single(approvedList);
        Assert.Equal("KV-2027-03", approved.ApprovalNumber);
        Assert.Equal("Entwurf Stand 1", approved.ApprovedProtocolMarkdown);

        // Editing approved draft must be blocked until reopened
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            councilSvc.SaveDraftProtocolAsync(meeting.Id, "Unerlaubt", null, kv.Id, canAccessKirchenvorstand: true));

        await councilSvc.ReopenProtocolToDraftAsync(meeting.Id, "Tippfehler korrigieren", kv.Id, canAccessKirchenvorstand: true);
        Assert.Empty(await councilSvc.GetApprovedProtocolsAsync(canAccessKirchenvorstand: true));

        var external = await councilSvc.ArchiveExternalApprovedProtocolAsync(
            "KV-Altsitzung 2025",
            new DateTime(2025, 11, 5, 19, 0, 0),
            "Pfarrhaus",
            kv.Id,
            null,
            new DateOnly(2025, 12, 3),
            "KV-2025-11",
            "Archivimport",
            "Altes Protokoll",
            null,
            null,
            kv.Id,
            canAccessKirchenvorstand: true);

        var archiveAfterImport = await councilSvc.GetApprovedProtocolsAsync(canAccessKirchenvorstand: true);
        Assert.Contains(archiveAfterImport, m => m.Id == external.Id && m.ApprovalNumber == "KV-2025-11");
    }

    [Fact]
    public async Task KirchenvorstandSchemaUpgrader_UpgradesLegacySqliteDatabaseWithoutKvColumns()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE "AspNetUsers" (
                    "Id" TEXT NOT NULL PRIMARY KEY
                );
                CREATE TABLE "ParishGroups" (
                    "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT
                );
                CREATE TABLE "WikiPages" (
                    "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                    "Slug" TEXT NOT NULL,
                    "Title" TEXT NOT NULL,
                    "Category" TEXT NOT NULL,
                    "MarkdownContent" TEXT NOT NULL,
                    "GroupId" INTEGER NULL,
                    "EnableBuffetList" INTEGER NOT NULL,
                    "BuffetTitle" TEXT NULL,
                    "UpdatedAt" TEXT NOT NULL,
                    "UpdatedByUserId" TEXT NULL
                );
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(conn)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await KirchenvorstandSchemaUpgrader.EnsureSchemaAsync(db);

        // Idempotent second call must also succeed
        await KirchenvorstandSchemaUpgrader.EnsureSchemaAsync(db);

        await using (var verifyCmd = conn.CreateCommand())
        {
            verifyCmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('CouncilMeetings', 'CouncilProtocolRevisions');";
            var count = Convert.ToInt32(await verifyCmd.ExecuteScalarAsync());
            Assert.Equal(2, count);
        }

        db.WikiPages.Add(new WikiPage
        {
            Slug = "legacy-kv-test",
            Title = "Legacy Test",
            Category = AppRoles.Kirchenvorstand,
            IsKirchenvorstandOnly = true,
            MarkdownContent = "OK"
        });
        await db.SaveChangesAsync();

        var saved = await db.WikiPages.SingleAsync(p => p.Slug == "legacy-kv-test");
        Assert.True(saved.IsKirchenvorstandOnly);
    }
}
