using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

public static class OnboardingSchemaUpgrader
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
            CREATE TABLE IF NOT EXISTS "UserOnboardingStates" (
                "UserId" TEXT NOT NULL CONSTRAINT "PK_UserOnboardingStates" PRIMARY KEY,
                "Status" INTEGER NOT NULL,
                "CurrentTopicKey" TEXT NULL,
                "CurrentStepIndex" INTEGER NOT NULL,
                "CompletedTopicKeysCsv" TEXT NOT NULL,
                "HideResumeBanner" INTEGER NOT NULL,
                "UpdatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_UserOnboardingStates_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
            );
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
