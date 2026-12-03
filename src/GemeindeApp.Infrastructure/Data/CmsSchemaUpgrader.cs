using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

public static class CmsSchemaUpgrader
{
    public static async Task EnsureCmsTablesAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        if (!db.Database.IsSqlite())
        {
            return;
        }

        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync(ct);
        }

        var cmsPagesExists = false;
        await using (var checkCmd = conn.CreateCommand())
        {
            checkCmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'CmsPages';";
            cmsPagesExists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync(ct)) > 0;
        }

        if (cmsPagesExists)
        {
            await EnsureNewsletterColumnsAsync(conn, ct);
            await EnsureSidebarColumnsAsync(conn, ct);
            return;
        }

        const string sql = """
            CREATE TABLE IF NOT EXISTS "CmsPages" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsPages" PRIMARY KEY AUTOINCREMENT,
                "Slug" TEXT NOT NULL,
                "NavTitle" TEXT NOT NULL,
                "Title" TEXT NOT NULL,
                "Subtitle" TEXT NULL,
                "HeroBadge" TEXT NULL,
                "HeroImageUrl" TEXT NULL,
                "AudienceQuestion" TEXT NULL,
                "IconEmoji" TEXT NOT NULL,
                "PrimaryCtaText" TEXT NULL,
                "PrimaryCtaUrl" TEXT NULL,
                "SecondaryCtaText" TEXT NULL,
                "SecondaryCtaUrl" TEXT NULL,
                "ParentPageId" INTEGER NULL,
                "ShowInMainNav" INTEGER NOT NULL,
                "HasSidebar" INTEGER NOT NULL DEFAULT 0,
                "HighlightSidebar" INTEGER NOT NULL DEFAULT 0,
                "SortOrder" INTEGER NOT NULL,
                "IsPublished" INTEGER NOT NULL,
                "UpdatedAtUtc" TEXT NOT NULL,
                "UpdatedByUserId" TEXT NULL,
                CONSTRAINT "FK_CmsPages_CmsPages_ParentPageId" FOREIGN KEY ("ParentPageId") REFERENCES "CmsPages" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_CmsPages_AspNetUsers_UpdatedByUserId" FOREIGN KEY ("UpdatedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CmsPages_Slug" ON "CmsPages" ("Slug");
            CREATE INDEX IF NOT EXISTS "IX_CmsPages_ParentPageId" ON "CmsPages" ("ParentPageId");
            CREATE INDEX IF NOT EXISTS "IX_CmsPages_UpdatedByUserId" ON "CmsPages" ("UpdatedByUserId");

            CREATE TABLE IF NOT EXISTS "CmsBlocks" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsBlocks" PRIMARY KEY AUTOINCREMENT,
                "CmsPageId" INTEGER NOT NULL,
                "BlockType" INTEGER NOT NULL,
                "Region" INTEGER NOT NULL DEFAULT 0,
                "Heading" TEXT NULL,
                "Subheading" TEXT NULL,
                "MarkdownBody" TEXT NULL,
                "ImageUrl" TEXT NULL,
                "ImagePosition" TEXT NOT NULL,
                "PayloadJson" TEXT NULL,
                "SortOrder" INTEGER NOT NULL,
                "IsVisible" INTEGER NOT NULL,
                CONSTRAINT "FK_CmsBlocks_CmsPages_CmsPageId" FOREIGN KEY ("CmsPageId") REFERENCES "CmsPages" ("Id") ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS "IX_CmsBlocks_CmsPageId" ON "CmsBlocks" ("CmsPageId");

            CREATE TABLE IF NOT EXISTS "CmsContacts" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsContacts" PRIMARY KEY AUTOINCREMENT,
                "Name" TEXT NOT NULL,
                "RoleTitle" TEXT NOT NULL,
                "Department" TEXT NOT NULL,
                "Phone" TEXT NULL,
                "Email" TEXT NULL,
                "OfficeHours" TEXT NULL,
                "Address" TEXT NULL,
                "PhotoUrl" TEXT NULL,
                "SortOrder" INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS "CmsNewsItems" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsNewsItems" PRIMARY KEY AUTOINCREMENT,
                "Slug" TEXT NOT NULL,
                "Title" TEXT NOT NULL,
                "Summary" TEXT NOT NULL,
                "MarkdownContent" TEXT NOT NULL,
                "ImageUrl" TEXT NULL,
                "PillarSlug" TEXT NULL,
                "AuthorName" TEXT NOT NULL,
                "PublishedAtUtc" TEXT NOT NULL,
                "ExpiresAtUtc" TEXT NULL,
                "IsPinned" INTEGER NOT NULL,
                "IsPublished" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CmsNewsItems_Slug" ON "CmsNewsItems" ("Slug");

            CREATE TABLE IF NOT EXISTS "CmsNewsletterIssues" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsNewsletterIssues" PRIMARY KEY AUTOINCREMENT,
                "Title" TEXT NOT NULL,
                "IssueLabel" TEXT NOT NULL,
                "Summary" TEXT NULL,
                "PdfUrl" TEXT NOT NULL,
                "PreviewImageUrl" TEXT NULL,
                "PeriodStart" TEXT NULL,
                "PeriodEnd" TEXT NULL,
                "PublishedDate" TEXT NOT NULL,
                "IsPublished" INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS "CmsNewsletterSubscribers" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsNewsletterSubscribers" PRIMARY KEY AUTOINCREMENT,
                "Email" TEXT NOT NULL,
                "ConfirmationToken" TEXT NOT NULL,
                "UnsubscribeToken" TEXT NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                "ConfirmedAtUtc" TEXT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CmsNewsletterSubscribers_Email" ON "CmsNewsletterSubscribers" ("Email");

            CREATE TABLE IF NOT EXISTS "CmsSermons" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsSermons" PRIMARY KEY AUTOINCREMENT,
                "Slug" TEXT NOT NULL,
                "Title" TEXT NOT NULL,
                "PreacherName" TEXT NOT NULL,
                "BibleReference" TEXT NULL,
                "LiturgicalOccasion" TEXT NULL,
                "ServiceDate" TEXT NOT NULL,
                "Summary" TEXT NULL,
                "MarkdownContent" TEXT NOT NULL,
                "AudioUrl" TEXT NULL,
                "IsPublished" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CmsSermons_Slug" ON "CmsSermons" ("Slug");

            CREATE TABLE IF NOT EXISTS "CmsMediaAssets" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsMediaAssets" PRIMARY KEY AUTOINCREMENT,
                "FileName" TEXT NOT NULL,
                "OriginalName" TEXT NOT NULL,
                "ContentType" TEXT NOT NULL,
                "SizeBytes" INTEGER NOT NULL,
                "Category" TEXT NOT NULL,
                "AltText" TEXT NULL,
                "UploadedAtUtc" TEXT NOT NULL,
                "UploadedByUserId" TEXT NULL,
                CONSTRAINT "FK_CmsMediaAssets_AspNetUsers_UploadedByUserId" FOREIGN KEY ("UploadedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CmsMediaAssets_FileName" ON "CmsMediaAssets" ("FileName");
            CREATE INDEX IF NOT EXISTS "IX_CmsMediaAssets_UploadedByUserId" ON "CmsMediaAssets" ("UploadedByUserId");
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);

        await EnsureNewsletterColumnsAsync(conn, ct);
        await EnsureSidebarColumnsAsync(conn, ct);
    }

    private static async Task EnsureSidebarColumnsAsync(System.Data.Common.DbConnection conn, CancellationToken ct)
    {
        await EnsureColumnsAsync(conn, "CmsPages",
        [
            ("HasSidebar", "INTEGER NOT NULL DEFAULT 0"),
            ("HighlightSidebar", "INTEGER NOT NULL DEFAULT 0")
        ], ct);

        await EnsureColumnsAsync(conn, "CmsBlocks",
        [
            ("Region", "INTEGER NOT NULL DEFAULT 0")
        ], ct);

        await EnsureColumnsAsync(conn, "CmsContacts",
        [
            ("PhotoUrl", "TEXT NULL")
        ], ct);
    }

    private static async Task EnsureColumnsAsync(
        System.Data.Common.DbConnection conn,
        string tableName,
        (string Name, string Definition)[] columns,
        CancellationToken ct)
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var pragmaCmd = conn.CreateCommand())
        {
            pragmaCmd.CommandText = $"PRAGMA table_info(\"{tableName}\");";
            await using var reader = await pragmaCmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                if (!reader.IsDBNull(1))
                {
                    existing.Add(reader.GetString(1));
                }
            }
        }

        foreach (var (name, def) in columns)
        {
            if (existing.Contains(name)) continue;
            await using var alterCmd = conn.CreateCommand();
            alterCmd.CommandText = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{name}\" {def};";
            await alterCmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task EnsureNewsletterColumnsAsync(System.Data.Common.DbConnection conn, CancellationToken ct)
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var pragmaCmd = conn.CreateCommand())
        {
            pragmaCmd.CommandText = "PRAGMA table_info(\"CmsNewsletterIssues\");";
            await using var reader = await pragmaCmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                if (!reader.IsDBNull(1))
                {
                    existing.Add(reader.GetString(1));
                }
            }
        }

        string[] columnsToAdd = ["PreviewImageUrl", "PeriodStart", "PeriodEnd"];
        foreach (var col in columnsToAdd)
        {
            if (existing.Contains(col)) continue;
            await using var alterCmd = conn.CreateCommand();
            alterCmd.CommandText = $"ALTER TABLE \"CmsNewsletterIssues\" ADD COLUMN \"{col}\" TEXT NULL;";
            await alterCmd.ExecuteNonQueryAsync(ct);
        }
    }
}
