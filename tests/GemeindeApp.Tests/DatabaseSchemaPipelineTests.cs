using GemeindeApp.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GemeindeApp.Tests;

public class DatabaseSchemaPipelineTests
{
    [Fact]
    public async Task EnsureAllSchemasUpToDate_IsIdempotent_AndCreatesAllRequiredTables()
    {
        using var factory = new TestDbFactory();
        await using var db = await factory.CreateDbContextAsync();

        await DatabaseSchemaPipeline.EnsureAllSchemasUpToDateAsync(db);
        await DatabaseSchemaPipeline.EnsureAllSchemasUpToDateAsync(db);

        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync();
        }

        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table';";
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        Assert.Contains("CmsPages", tables);
        Assert.Contains("CouncilMeetings", tables);
        Assert.Contains("SupportTickets", tables);
        Assert.Contains("TicketChecklistItems", tables);
        Assert.Contains("TicketSettings", tables);
        Assert.Contains("UserOnboardingStates", tables);
    }

    [Fact]
    public async Task TicketSchemaUpgrader_AddsNewColumnsToLegacySupportTicketsTable()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        // Simulate legacy schema before ticket expansion
        await using (var setup = conn.CreateCommand())
        {
            setup.CommandText = """
                CREATE TABLE "AspNetUsers" ("Id" TEXT NOT NULL PRIMARY KEY);
                CREATE TABLE "ParishGroups" ("Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT);
                CREATE TABLE "SupportTickets" (
                    "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                    "Type" INTEGER NOT NULL,
                    "Priority" INTEGER NOT NULL,
                    "Status" INTEGER NOT NULL,
                    "Title" TEXT NOT NULL,
                    "Description" TEXT NOT NULL,
                    "CreatedByUserId" TEXT NOT NULL,
                    "CreatedAtUtc" TEXT NOT NULL,
                    "UpdatedAtUtc" TEXT NOT NULL
                );
                """;
            await setup.ExecuteNonQueryAsync();
        }

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(conn)
            .Options;
        await using var db = new ApplicationDbContext(options);

        await TicketSchemaUpgrader.EnsureSchemaAsync(db);
        await TicketSchemaUpgrader.EnsureSchemaAsync(db); // idempotent second call

        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA table_info(\"SupportTickets\");";
            await using var reader = await pragma.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(1));
            }
        }

        Assert.Contains("AssignedToUserId", columns);
        Assert.Contains("AssignedToGroupId", columns);
        Assert.Contains("DueDateUtc", columns);
        Assert.Contains("IsPrivate", columns);
        Assert.Contains("PhotoUrl", columns);
    }
}
