using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

public static class TicketSchemaUpgrader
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

        const string createTablesSql = """
            CREATE TABLE IF NOT EXISTS "SupportTickets" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_SupportTickets" PRIMARY KEY AUTOINCREMENT,
                "Type" INTEGER NOT NULL,
                "Priority" INTEGER NOT NULL,
                "Status" INTEGER NOT NULL,
                "Title" TEXT NOT NULL,
                "Description" TEXT NOT NULL,
                "AdminNotes" TEXT NULL,
                "AffectedArea" TEXT NULL,
                "CreatedByUserId" TEXT NOT NULL,
                "AssignedToUserId" TEXT NULL,
                "AssignedToGroupId" INTEGER NULL,
                "DueDateUtc" TEXT NULL,
                "IsPrivate" INTEGER NOT NULL DEFAULT 0,
                "PhotoUrl" TEXT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                "UpdatedAtUtc" TEXT NOT NULL,
                "StatusUpdatedByUserId" TEXT NULL,
                "ClosedAtUtc" TEXT NULL,
                CONSTRAINT "FK_SupportTickets_AspNetUsers_CreatedByUserId" FOREIGN KEY ("CreatedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_SupportTickets_AspNetUsers_AssignedToUserId" FOREIGN KEY ("AssignedToUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_SupportTickets_ParishGroups_AssignedToGroupId" FOREIGN KEY ("AssignedToGroupId") REFERENCES "ParishGroups" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_SupportTickets_AspNetUsers_StatusUpdatedByUserId" FOREIGN KEY ("StatusUpdatedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_SupportTickets_CreatedByUserId" ON "SupportTickets" ("CreatedByUserId");
            CREATE INDEX IF NOT EXISTS "IX_SupportTickets_Status" ON "SupportTickets" ("Status");
            CREATE INDEX IF NOT EXISTS "IX_SupportTickets_Priority" ON "SupportTickets" ("Priority");

            CREATE TABLE IF NOT EXISTS "TicketComments" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_TicketComments" PRIMARY KEY AUTOINCREMENT,
                "TicketId" INTEGER NOT NULL,
                "ParentCommentId" INTEGER NULL,
                "AuthorUserId" TEXT NOT NULL,
                "Content" TEXT NOT NULL,
                "IsAdminAuthor" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_TicketComments_SupportTickets_TicketId" FOREIGN KEY ("TicketId") REFERENCES "SupportTickets" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_TicketComments_TicketComments_ParentCommentId" FOREIGN KEY ("ParentCommentId") REFERENCES "TicketComments" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_TicketComments_AspNetUsers_AuthorUserId" FOREIGN KEY ("AuthorUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS "IX_TicketComments_TicketId" ON "TicketComments" ("TicketId");
            CREATE INDEX IF NOT EXISTS "IX_TicketComments_ParentCommentId" ON "TicketComments" ("ParentCommentId");
            CREATE INDEX IF NOT EXISTS "IX_TicketComments_AuthorUserId" ON "TicketComments" ("AuthorUserId");

            CREATE TABLE IF NOT EXISTS "TicketChecklistItems" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_TicketChecklistItems" PRIMARY KEY AUTOINCREMENT,
                "TicketId" INTEGER NOT NULL,
                "Title" TEXT NOT NULL,
                "IsDone" INTEGER NOT NULL DEFAULT 0,
                "SortOrder" INTEGER NOT NULL DEFAULT 0,
                "CompletedByUserId" TEXT NULL,
                "CompletedAtUtc" TEXT NULL,
                CONSTRAINT "FK_TicketChecklistItems_SupportTickets_TicketId" FOREIGN KEY ("TicketId") REFERENCES "SupportTickets" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_TicketChecklistItems_AspNetUsers_CompletedByUserId" FOREIGN KEY ("CompletedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_TicketChecklistItems_TicketId" ON "TicketChecklistItems" ("TicketId");

            CREATE TABLE IF NOT EXISTS "TicketSettings" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_TicketSettings" PRIMARY KEY,
                "DefaultMaintenanceUserId" TEXT NULL,
                "DefaultMaintenanceGroupId" INTEGER NULL,
                "UpdatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_TicketSettings_AspNetUsers_DefaultMaintenanceUserId" FOREIGN KEY ("DefaultMaintenanceUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_TicketSettings_ParishGroups_DefaultMaintenanceGroupId" FOREIGN KEY ("DefaultMaintenanceGroupId") REFERENCES "ParishGroups" ("Id") ON DELETE SET NULL
            );
            """;

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = createTablesSql;
            await cmd.ExecuteNonQueryAsync(ct);
        }

        // Idempotently upgrade existing SupportTickets & AspNetUsers tables
        await EnsureColumnAsync(conn, "SupportTickets", "AssignedToUserId", "TEXT NULL", ct);
        await EnsureColumnAsync(conn, "SupportTickets", "AssignedToGroupId", "INTEGER NULL", ct);
        await EnsureColumnAsync(conn, "SupportTickets", "DueDateUtc", "TEXT NULL", ct);
        await EnsureColumnAsync(conn, "SupportTickets", "IsPrivate", "INTEGER NOT NULL DEFAULT 0", ct);
        await EnsureColumnAsync(conn, "SupportTickets", "PhotoUrl", "TEXT NULL", ct);
        await EnsureColumnAsync(conn, "AspNetUsers", "ReceiveTicketCommentEmails", "INTEGER NOT NULL DEFAULT 1", ct);

        await using (var idxCmd = conn.CreateCommand())
        {
            idxCmd.CommandText = """
                CREATE INDEX IF NOT EXISTS "IX_SupportTickets_AssignedToUserId" ON "SupportTickets" ("AssignedToUserId");
                CREATE INDEX IF NOT EXISTS "IX_SupportTickets_AssignedToGroupId" ON "SupportTickets" ("AssignedToGroupId");
                """;
            await idxCmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task EnsureColumnAsync(
        DbConnection conn,
        string tableName,
        string columnName,
        string columnDefinition,
        CancellationToken ct)
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = $"PRAGMA table_info(\"{tableName}\");";
            await using var reader = await pragma.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                existing.Add(reader.GetString(1));
            }
        }

        if (existing.Count == 0 || existing.Contains(columnName))
        {
            return;
        }

        await using var alter = conn.CreateCommand();
        alter.CommandText = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {columnDefinition};";
        await alter.ExecuteNonQueryAsync(ct);
    }
}
