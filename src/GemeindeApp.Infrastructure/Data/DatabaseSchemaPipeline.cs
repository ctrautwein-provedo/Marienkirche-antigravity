using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

/// <summary>
/// Central, strictly idempotent SQLite schema upgrade pipeline.
/// Runs both on application startup (DbSeeder) and during backup restore staging
/// so older backups are safely upgraded to the current application schema before going live.
/// </summary>
public static class DatabaseSchemaPipeline
{
    public const int CurrentSchemaVersion = 1;

    public static async Task EnsureAllSchemasUpToDateAsync(
        ApplicationDbContext db,
        int? sourceSchemaVersion = null,
        CancellationToken ct = default)
    {
        await db.Database.EnsureCreatedAsync(ct);
        await CmsSchemaUpgrader.EnsureCmsTablesAsync(db, ct);
        await KirchenvorstandSchemaUpgrader.EnsureSchemaAsync(db, ct);
        await GroupSchemaUpgrader.EnsureSchemaAsync(db, ct);
        await TicketSchemaUpgrader.EnsureSchemaAsync(db, ct);
        await OnboardingSchemaUpgrader.EnsureSchemaAsync(db, ct);

        // Future versioned data migrations can be hooked in here:
        // if (sourceSchemaVersion is < 2) { ... }
        _ = sourceSchemaVersion;
    }
}
