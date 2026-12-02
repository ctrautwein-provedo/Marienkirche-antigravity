using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

public static class KirchenvorstandSchemaUpgrader
{
    public static async Task EnsureSchemaAsync(ApplicationDbContext db, CancellationToken ct = default)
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

        var hasKvColumn = false;
        await using (var pragmaCmd = conn.CreateCommand())
        {
            pragmaCmd.CommandText = "PRAGMA table_info(\"WikiPages\");";
            await using var reader = await pragmaCmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var colName = reader.IsDBNull(1) ? "" : reader.GetString(1);
                if (string.Equals(colName, "IsKirchenvorstandOnly", StringComparison.OrdinalIgnoreCase))
                {
                    hasKvColumn = true;
                    break;
                }
            }
        }

        if (!hasKvColumn)
        {
            await using var alterCmd = conn.CreateCommand();
            alterCmd.CommandText = "ALTER TABLE \"WikiPages\" ADD COLUMN \"IsKirchenvorstandOnly\" INTEGER NOT NULL DEFAULT 0;";
            await alterCmd.ExecuteNonQueryAsync(ct);
        }

        const string createSql = """
            CREATE TABLE IF NOT EXISTS "CouncilMeetings" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CouncilMeetings" PRIMARY KEY AUTOINCREMENT,
                "Title" TEXT NOT NULL,
                "StartLocal" TEXT NOT NULL,
                "EndLocal" TEXT NOT NULL,
                "Location" TEXT NOT NULL,
                "AgendaMarkdown" TEXT NULL,
                "Notes" TEXT NULL,
                "MinuteTakerUserId" TEXT NULL,
                "DevotionUserId" TEXT NULL,
                "DevotionTopic" TEXT NULL,
                "ProtocolStatus" INTEGER NOT NULL,
                "DraftProtocolMarkdown" TEXT NULL,
                "DraftProtocolFileName" TEXT NULL,
                "DraftProtocolOriginalFileName" TEXT NULL,
                "DraftUpdatedAtUtc" TEXT NULL,
                "DraftUpdatedByUserId" TEXT NULL,
                "ApprovedProtocolMarkdown" TEXT NULL,
                "ApprovedProtocolFileName" TEXT NULL,
                "ApprovedProtocolOriginalFileName" TEXT NULL,
                "ProtocolApprovedOn" TEXT NULL,
                "ApprovalNumber" TEXT NULL,
                "ApprovedInMeetingNote" TEXT NULL,
                "ProtocolApprovedByUserId" TEXT NULL,
                "ProtocolApprovedAtUtc" TEXT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                "CreatedByUserId" TEXT NULL,
                CONSTRAINT "FK_CouncilMeetings_AspNetUsers_MinuteTakerUserId" FOREIGN KEY ("MinuteTakerUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_CouncilMeetings_AspNetUsers_DevotionUserId" FOREIGN KEY ("DevotionUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_CouncilMeetings_AspNetUsers_DraftUpdatedByUserId" FOREIGN KEY ("DraftUpdatedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_CouncilMeetings_AspNetUsers_ProtocolApprovedByUserId" FOREIGN KEY ("ProtocolApprovedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_CouncilMeetings_AspNetUsers_CreatedByUserId" FOREIGN KEY ("CreatedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_CouncilMeetings_StartLocal" ON "CouncilMeetings" ("StartLocal");
            CREATE INDEX IF NOT EXISTS "IX_CouncilMeetings_ProtocolStatus" ON "CouncilMeetings" ("ProtocolStatus");
            CREATE INDEX IF NOT EXISTS "IX_CouncilMeetings_MinuteTakerUserId" ON "CouncilMeetings" ("MinuteTakerUserId");
            CREATE INDEX IF NOT EXISTS "IX_CouncilMeetings_DevotionUserId" ON "CouncilMeetings" ("DevotionUserId");
            CREATE INDEX IF NOT EXISTS "IX_CouncilMeetings_DraftUpdatedByUserId" ON "CouncilMeetings" ("DraftUpdatedByUserId");
            CREATE INDEX IF NOT EXISTS "IX_CouncilMeetings_ProtocolApprovedByUserId" ON "CouncilMeetings" ("ProtocolApprovedByUserId");
            CREATE INDEX IF NOT EXISTS "IX_CouncilMeetings_CreatedByUserId" ON "CouncilMeetings" ("CreatedByUserId");

            CREATE TABLE IF NOT EXISTS "CouncilProtocolRevisions" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CouncilProtocolRevisions" PRIMARY KEY AUTOINCREMENT,
                "CouncilMeetingId" INTEGER NOT NULL,
                "MarkdownContent" TEXT NOT NULL,
                "Summary" TEXT NULL,
                "IsApprovalSnapshot" INTEGER NOT NULL,
                "EditedAtUtc" TEXT NOT NULL,
                "EditedByUserId" TEXT NULL,
                CONSTRAINT "FK_CouncilProtocolRevisions_CouncilMeetings_CouncilMeetingId" FOREIGN KEY ("CouncilMeetingId") REFERENCES "CouncilMeetings" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_CouncilProtocolRevisions_AspNetUsers_EditedByUserId" FOREIGN KEY ("EditedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_CouncilProtocolRevisions_CouncilMeetingId" ON "CouncilProtocolRevisions" ("CouncilMeetingId");
            CREATE INDEX IF NOT EXISTS "IX_CouncilProtocolRevisions_EditedByUserId" ON "CouncilProtocolRevisions" ("EditedByUserId");
            """;

        await using var createCmd = conn.CreateCommand();
        createCmd.CommandText = createSql;
        await createCmd.ExecuteNonQueryAsync(ct);
    }
}
