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

        const string sql = """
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
                "CreatedAtUtc" TEXT NOT NULL,
                "UpdatedAtUtc" TEXT NOT NULL,
                "StatusUpdatedByUserId" TEXT NULL,
                "ClosedAtUtc" TEXT NULL,
                CONSTRAINT "FK_SupportTickets_AspNetUsers_CreatedByUserId" FOREIGN KEY ("CreatedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE,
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
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
