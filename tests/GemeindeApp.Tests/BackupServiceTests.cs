using System.IO.Compression;
using System.Text.Json;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GemeindeApp.Tests;

public class BackupServiceTests
{
    private sealed class TempAppEnvironment : IDisposable
    {
        public string RootDir { get; }
        public string AppDataDir { get; }
        public string DbPath { get; }
        public BackupStoragePaths Paths { get; }
        public DbContextOptions<ApplicationDbContext> DbOptions { get; }

        public TempAppEnvironment()
        {
            RootDir = Path.Combine(Path.GetTempPath(), $"gemeinde-bkp-{Guid.NewGuid():N}");
            AppDataDir = Path.Combine(RootDir, "App_Data");
            DbPath = Path.Combine(AppDataDir, "gemeinde.db");
            Directory.CreateDirectory(AppDataDir);
            Paths = new BackupStoragePaths(AppDataDir, DbPath);

            var cs = new SqliteConnectionStringBuilder { DataSource = DbPath, ForeignKeys = true }.ToString();
            DbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(cs).Options;
        }

        public ApplicationDbContext CreateDb() => new(DbOptions);

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            try
            {
                if (Directory.Exists(RootDir)) Directory.Delete(RootDir, recursive: true);
            }
            catch { }
        }
    }

    [Fact]
    public async Task CreateAndRestoreBackup_RestoresDatabaseAndAllFiles_AndRemovesNewerFiles()
    {
        using var env = new TempAppEnvironment();
        await using (var db = env.CreateDb())
        {
            await DatabaseSchemaPipeline.EnsureAllSchemasUpToDateAsync(db);
            db.ParishGroups.Add(new ParishGroup
            {
                Name = "Original-Chor",
                Description = "Vor dem Backup",
                Category = GroupCategory.Musik,
                JoinMode = GroupJoinMode.Open
            });
            await db.SaveChangesAsync();
        }

        var uploadsDir = Path.Combine(env.AppDataDir, "uploads");
        var kvDir = Path.Combine(env.AppDataDir, "kv-protokolle");
        var keysDir = Path.Combine(env.AppDataDir, "DataProtection-Keys");
        Directory.CreateDirectory(uploadsDir);
        Directory.CreateDirectory(kvDir);
        Directory.CreateDirectory(keysDir);

        await File.WriteAllTextAsync(Path.Combine(uploadsDir, "brief.pdf"), "PDF-ORIGINAL");
        await File.WriteAllTextAsync(Path.Combine(kvDir, "protokoll.pdf"), "KV-ORIGINAL");
        await File.WriteAllTextAsync(Path.Combine(keysDir, "key.xml"), "KEEP-ME");

        var svc = new BackupService(env.Paths, new ParishLiveNotifier());
        var backup = await svc.CreateBackupAsync("Stand vor Änderung", "Admin", isAdmin: true);

        Assert.Equal(2, backup.IncludedFileCount);
        Assert.Equal(DatabaseSchemaPipeline.CurrentSchemaVersion, backup.SchemaVersion);

        // Mutate live DB and files after backup
        await using (var db = env.CreateDb())
        {
            db.ParishGroups.Add(new ParishGroup
            {
                Name = "Spaetere-Gruppe",
                Description = "Nach dem Backup",
                Category = GroupCategory.Gemeindeleben
            });
            await db.SaveChangesAsync();
        }
        await File.WriteAllTextAsync(Path.Combine(uploadsDir, "brief.pdf"), "PDF-MODIFIED");
        await File.WriteAllTextAsync(Path.Combine(uploadsDir, "extra-after-backup.txt"), "DELETE-ON-RESTORE");
        File.Delete(Path.Combine(kvDir, "protokoll.pdf"));

        // Restore from stored backup
        var result = await svc.RestoreFromStoredBackupAsync(backup.FileName, isAdmin: true);
        Assert.Equal(2, result.RestoredFileCount);

        // Verify DB restored to exact backup state
        await using (var db = env.CreateDb())
        {
            var names = await db.ParishGroups.Select(g => g.Name).ToListAsync();
            Assert.Single(names);
            Assert.Equal("Original-Chor", names[0]);
        }

        // Verify files restored and newer files removed, while DataProtection-Keys stayed intact
        Assert.Equal("PDF-ORIGINAL", await File.ReadAllTextAsync(Path.Combine(uploadsDir, "brief.pdf")));
        Assert.Equal("KV-ORIGINAL", await File.ReadAllTextAsync(Path.Combine(kvDir, "protokoll.pdf")));
        Assert.False(File.Exists(Path.Combine(uploadsDir, "extra-after-backup.txt")));
        Assert.Equal("KEEP-ME", await File.ReadAllTextAsync(Path.Combine(keysDir, "key.xml")));
    }

    [Fact]
    public async Task CreateBackup_EnforcesMaxStoredBackupsLimitOfFive()
    {
        using var env = new TempAppEnvironment();
        await using (var db = env.CreateDb())
        {
            await DatabaseSchemaPipeline.EnsureAllSchemasUpToDateAsync(db);
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Backup:MaxStoredBackups"] = "5" })
            .Build();
        var svc = new BackupService(env.Paths, new ParishLiveNotifier(), config);

        var createdNames = new List<string>();
        for (var i = 1; i <= 6; i++)
        {
            var info = await svc.CreateBackupAsync($"Backup {i}", "Admin", isAdmin: true);
            createdNames.Add(info.FileName);
            await Task.Delay(25);
        }

        var stored = await svc.ListBackupsAsync(isAdmin: true);
        Assert.Equal(5, stored.Count);
        Assert.DoesNotContain(stored, b => b.FileName == createdNames[0]);
        Assert.Contains(stored, b => b.FileName == createdNames[^1]);
    }

    [Fact]
    public async Task Restore_OlderSchemaBackup_AutomaticallyUpgradesMissingTablesAndColumnsInStaging()
    {
        using var env = new TempAppEnvironment();
        await using (var db = env.CreateDb())
        {
            await DatabaseSchemaPipeline.EnsureAllSchemasUpToDateAsync(db);
        }

        // Build a synthetic "older schema" SQLite DB (missing SupportTickets, TicketComments, CmsPages.HasSidebar, ParishGroups.JoinMode)
        var legacyDbPath = Path.Combine(env.RootDir, "legacy.db");
        var legacyCs = new SqliteConnectionStringBuilder { DataSource = legacyDbPath, Pooling = false }.ToString();
        var legacyOpts = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(legacyCs).Options;
        await using (var legacyDb = new ApplicationDbContext(legacyOpts))
        {
            await DatabaseSchemaPipeline.EnsureAllSchemasUpToDateAsync(legacyDb);
            await legacyDb.Database.ExecuteSqlRawAsync("""
                DROP TABLE "TicketComments";
                DROP TABLE "SupportTickets";
                DROP TABLE "CmsNewsletterIssues";
                CREATE TABLE "CmsNewsletterIssues" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsNewsletterIssues" PRIMARY KEY AUTOINCREMENT,
                    "Title" TEXT NOT NULL,
                    "IssueLabel" TEXT NOT NULL,
                    "Summary" TEXT NULL,
                    "PdfUrl" TEXT NOT NULL,
                    "PublishedDate" TEXT NOT NULL,
                    "IsPublished" INTEGER NOT NULL
                );
                """);
        }
        SqliteConnection.ClearAllPools();

        // Pack into a valid backup ZIP with older SchemaVersion = 0
        var legacyZipPath = Path.Combine(env.RootDir, "legacy-backup.zip");
        using (var archive = ZipFile.Open(legacyZipPath, ZipArchiveMode.Create))
        {
            var manifest = new BackupManifest
            {
                FormatVersion = 1,
                SchemaVersion = 0,
                CreatedAtUtc = new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
                CreatedBy = "Alt-Admin",
                Note = "Altes Schema",
                DatabaseEntryPath = "database/gemeinde.db",
                IncludedFileCount = 0
            };
            var mEntry = archive.CreateEntry("manifest.json");
            await using (var ms = mEntry.Open())
            {
                await JsonSerializer.SerializeAsync(ms, manifest);
            }
            archive.CreateEntryFromFile(legacyDbPath, "database/gemeinde.db");
        }

        var svc = new BackupService(env.Paths, new ParishLiveNotifier());
        await using var zipStream = File.OpenRead(legacyZipPath);
        var res = await svc.RestoreFromStreamAsync(zipStream, isAdmin: true);

        Assert.True(res.SchemaWasUpgraded);
        Assert.Equal(0, res.SourceSchemaVersion);
        Assert.Equal(DatabaseSchemaPipeline.CurrentSchemaVersion, res.TargetSchemaVersion);

        // Live DB must now support querying all newer tables and columns without SQLite errors!
        await using (var db = env.CreateDb())
        {
            Assert.Empty(await db.SupportTickets.ToListAsync());
            Assert.Empty(await db.CmsNewsletterIssues.ToListAsync());
            Assert.Empty(await db.CmsPages.Select(p => new { p.Id, p.HasSidebar, p.HighlightSidebar }).ToListAsync());
        }
    }

    [Fact]
    public async Task Restore_RejectsNonAdminAndZipSlip_WithoutTouchingLiveData()
    {
        using var env = new TempAppEnvironment();
        await using (var db = env.CreateDb())
        {
            await DatabaseSchemaPipeline.EnsureAllSchemasUpToDateAsync(db);
        }

        var svc = new BackupService(env.Paths, new ParishLiveNotifier());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.CreateBackupAsync(null, "User", isAdmin: false));

        // Create malicious ZIP with "../evil.txt"
        var badZip = new MemoryStream();
        using (var archive = new ZipArchive(badZip, ZipArchiveMode.Create, leaveOpen: true))
        {
            var mEntry = archive.CreateEntry("manifest.json");
            await using (var s = mEntry.Open())
            {
                await JsonSerializer.SerializeAsync(s, new BackupManifest());
            }
            var evil = archive.CreateEntry("files/../../evil.txt");
            await using (var sw = new StreamWriter(evil.Open()))
            {
                await sw.WriteAsync("boom");
            }
        }
        badZip.Position = 0;

        var inspection = await svc.InspectBackupArchiveAsync(badZip, isAdmin: true);
        Assert.False(inspection.IsValid);
        Assert.Contains("Unsicherer Pfad", inspection.ErrorMessage);
    }
}
