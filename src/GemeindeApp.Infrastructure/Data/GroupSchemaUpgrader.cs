using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

public static class GroupSchemaUpgrader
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

        var hasJoinModeColumn = false;
        await using (var pragmaCmd = conn.CreateCommand())
        {
            pragmaCmd.CommandText = "PRAGMA table_info(\"ParishGroups\");";
            await using var reader = await pragmaCmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var colName = reader.IsDBNull(1) ? "" : reader.GetString(1);
                if (string.Equals(colName, "JoinMode", StringComparison.OrdinalIgnoreCase))
                {
                    hasJoinModeColumn = true;
                    break;
                }
            }
        }

        if (!hasJoinModeColumn)
        {
            await using (var alterCmd = conn.CreateCommand())
            {
                alterCmd.CommandText = "ALTER TABLE \"ParishGroups\" ADD COLUMN \"JoinMode\" INTEGER NOT NULL DEFAULT 0;";
                await alterCmd.ExecuteNonQueryAsync(ct);
            }

            await using (var migrateCmd = conn.CreateCommand())
            {
                migrateCmd.CommandText = "UPDATE \"ParishGroups\" SET \"JoinMode\" = CASE WHEN \"IsOpen\" = 1 THEN 0 ELSE 1 END;";
                await migrateCmd.ExecuteNonQueryAsync(ct);
            }
        }
    }
}
