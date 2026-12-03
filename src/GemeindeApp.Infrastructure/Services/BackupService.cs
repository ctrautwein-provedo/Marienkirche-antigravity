using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GemeindeApp.Infrastructure.Services;

public sealed record BackupStoragePaths(string AppDataPath, string DatabaseFilePath)
{
    public string BackupsDirectory => Path.Combine(AppDataPath, "backups");
}

public sealed class BackupManifest
{
    public int FormatVersion { get; set; } = 1;
    public int SchemaVersion { get; set; } = DatabaseSchemaPipeline.CurrentSchemaVersion;
    public string AppName { get; set; } = "GemeindeApp";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "Admin";
    public string? Note { get; set; }
    public string DatabaseEntryPath { get; set; } = "database/gemeinde.db";
    public string? DatabaseSha256 { get; set; }
    public int IncludedFileCount { get; set; }
    public Dictionary<string, string> FileRoots { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed record StoredBackupInfo(
    string FileName,
    long SizeBytes,
    DateTime CreatedAtUtc,
    string CreatedBy,
    string? Note,
    int SchemaVersion,
    int IncludedFileCount);

public sealed record BackupInspectionResult(
    bool IsValid,
    string? ErrorMessage,
    BackupManifest? Manifest,
    bool RequiresSchemaUpgrade);

public sealed record RestoreResult(
    int RestoredFileCount,
    int SourceSchemaVersion,
    int TargetSchemaVersion,
    bool SchemaWasUpgraded);

public sealed class BackupService
{
    private const int CurrentFormatVersion = 1;

    private static readonly SemaphoreSlim OperationLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> ExcludedAppDataDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "backups",
        "DataProtection-Keys",
        "tmp",
        ".tmp"
    };

    /// <summary>
    /// Logical role -> current subdirectory name under App_Data.
    /// Enables forward-compatible filesystem path remapping if folders are renamed in future versions.
    /// </summary>
    private static readonly Dictionary<string, string> CurrentLogicalFileRoots = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cmsUploads"] = "uploads",
        ["councilProtocols"] = "kv-protokolle"
    };

    private readonly BackupStoragePaths _paths;
    private readonly ParishLiveNotifier _notifier;
    private readonly IConfiguration? _configuration;

    public BackupService(
        BackupStoragePaths paths,
        ParishLiveNotifier notifier,
        IConfiguration? configuration = null)
    {
        _paths = paths;
        _notifier = notifier;
        _configuration = configuration;
    }

    public int GetMaxStoredBackups()
    {
        var configured = _configuration?.GetValue<int?>("Backup:MaxStoredBackups");
        return configured is > 0 ? configured.Value : 5;
    }

    public async Task<StoredBackupInfo> CreateBackupAsync(
        string? note,
        string actorDisplayName,
        bool isAdmin,
        CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        await OperationLock.WaitAsync(ct);
        var stagingDir = CreateTempDirectory("create");
        try
        {
            Directory.CreateDirectory(_paths.AppDataPath);
            Directory.CreateDirectory(_paths.BackupsDirectory);

            var nowUtc = DateTime.UtcNow;
            var stamp = nowUtc.ToString("yyyyMMdd-HHmmss");
            var suffix = Random.Shared.Next(100, 999);
            var fileName = $"gemeinde-backup-{stamp}-{suffix}.zip";
            var finalZipPath = Path.Combine(_paths.BackupsDirectory, fileName);

            // 1. Consistent online SQLite snapshot
            var stagedDbPath = Path.Combine(stagingDir, "gemeinde.db");
            await CreateConsistentSqliteSnapshotAsync(_paths.DatabaseFilePath, stagedDbPath, ct);
            var dbSha256 = await ComputeSha256Async(stagedDbPath, ct);

            // 2. Collect all non-excluded App_Data subdirectories
            var filesToPack = CollectAppDataFiles();

            var manifest = new BackupManifest
            {
                FormatVersion = CurrentFormatVersion,
                SchemaVersion = DatabaseSchemaPipeline.CurrentSchemaVersion,
                AppName = "GemeindeApp",
                CreatedAtUtc = nowUtc,
                CreatedBy = string.IsNullOrWhiteSpace(actorDisplayName) ? "Admin" : actorDisplayName.Trim(),
                Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                DatabaseEntryPath = "database/gemeinde.db",
                DatabaseSha256 = dbSha256,
                IncludedFileCount = filesToPack.Count,
                FileRoots = new Dictionary<string, string>(CurrentLogicalFileRoots, StringComparer.OrdinalIgnoreCase)
            };

            // 3. Build ZIP in staging, then move atomically into App_Data/backups
            var tempZipPath = Path.Combine(stagingDir, fileName);
            using (var archive = ZipFile.Open(tempZipPath, ZipArchiveMode.Create))
            {
                var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
                await using (var ms = manifestEntry.Open())
                {
                    await JsonSerializer.SerializeAsync(ms, manifest, JsonOptions, ct);
                }

                archive.CreateEntryFromFile(stagedDbPath, manifest.DatabaseEntryPath, CompressionLevel.Optimal);

                foreach (var (fullPath, relativePath) in filesToPack)
                {
                    var entryName = $"files/{relativePath.Replace('\\', '/')}";
                    archive.CreateEntryFromFile(fullPath, entryName, CompressionLevel.Optimal);
                }
            }

            File.Move(tempZipPath, finalZipPath, overwrite: true);
            EnforceRetentionLimit();

            var fileInfo = new FileInfo(finalZipPath);
            return new StoredBackupInfo(
                fileName,
                fileInfo.Length,
                manifest.CreatedAtUtc,
                manifest.CreatedBy,
                manifest.Note,
                manifest.SchemaVersion,
                manifest.IncludedFileCount);
        }
        finally
        {
            TryDeleteDirectory(stagingDir);
            OperationLock.Release();
        }
    }

    public Task<IReadOnlyList<StoredBackupInfo>> ListBackupsAsync(bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        if (!Directory.Exists(_paths.BackupsDirectory))
        {
            return Task.FromResult<IReadOnlyList<StoredBackupInfo>>([]);
        }

        var result = new List<StoredBackupInfo>();
        foreach (var path in Directory.GetFiles(_paths.BackupsDirectory, "*.zip"))
        {
            ct.ThrowIfCancellationRequested();
            var fi = new FileInfo(path);
            BackupManifest? manifest = null;
            try
            {
                using var archive = ZipFile.OpenRead(path);
                manifest = ReadManifestFromArchive(archive);
            }
            catch
            {
                // Keep listing even if a file is malformed; inspection will flag it before restore
            }

            result.Add(new StoredBackupInfo(
                fi.Name,
                fi.Length,
                manifest?.CreatedAtUtc ?? fi.CreationTimeUtc,
                manifest?.CreatedBy ?? "Unbekannt",
                manifest?.Note,
                manifest?.SchemaVersion ?? 0,
                manifest?.IncludedFileCount ?? 0));
        }

        IReadOnlyList<StoredBackupInfo> ordered = result
            .OrderByDescending(b => b.CreatedAtUtc)
            .ThenByDescending(b => b.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Task.FromResult(ordered);
    }

    public string? GetStoredBackupFilePath(string fileName, bool isAdmin)
    {
        EnsureAdmin(isAdmin);
        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName) || !safeName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var fullPath = Path.Combine(_paths.BackupsDirectory, safeName);
        return File.Exists(fullPath) ? fullPath : null;
    }

    public async Task DeleteBackupAsync(string fileName, bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        await OperationLock.WaitAsync(ct);
        try
        {
            var fullPath = GetStoredBackupFilePath(fileName, isAdmin);
            if (fullPath is not null && File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        finally
        {
            OperationLock.Release();
        }
    }

    public async Task<BackupInspectionResult> InspectBackupArchiveAsync(Stream zipStream, bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        var stagingDir = CreateTempDirectory("inspect");
        try
        {
            var tempZip = Path.Combine(stagingDir, "upload.zip");
            await using (var fs = File.Create(tempZip))
            {
                await zipStream.CopyToAsync(fs, ct);
            }

            return await InspectZipFileCoreAsync(tempZip, stagingDir, ct);
        }
        catch (Exception ex)
        {
            return new BackupInspectionResult(false, $"Ungültiges Backup-Archiv: {ex.Message}", null, false);
        }
        finally
        {
            TryDeleteDirectory(stagingDir);
        }
    }

    public async Task<StoredBackupInfo> SaveUploadedBackupAsync(
        Stream zipStream,
        string originalFileName,
        bool isAdmin,
        CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        await OperationLock.WaitAsync(ct);
        var stagingDir = CreateTempDirectory("upload-save");
        try
        {
            Directory.CreateDirectory(_paths.BackupsDirectory);

            var tempZip = Path.Combine(stagingDir, "upload.zip");
            await using (var fs = File.Create(tempZip))
            {
                await zipStream.CopyToAsync(fs, ct);
            }

            var inspection = await InspectZipFileCoreAsync(tempZip, stagingDir, ct);
            if (!inspection.IsValid || inspection.Manifest is null)
            {
                throw new InvalidOperationException(inspection.ErrorMessage ?? "Das hochgeladene Backup ist ungültig.");
            }

            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            var suffix = Random.Shared.Next(100, 999);
            var safeFileName = $"gemeinde-backup-upload-{stamp}-{suffix}.zip";
            var targetPath = Path.Combine(_paths.BackupsDirectory, safeFileName);

            File.Move(tempZip, targetPath, overwrite: true);
            EnforceRetentionLimit();

            var fi = new FileInfo(targetPath);
            return new StoredBackupInfo(
                safeFileName,
                fi.Length,
                inspection.Manifest.CreatedAtUtc,
                inspection.Manifest.CreatedBy,
                inspection.Manifest.Note ?? Path.GetFileName(originalFileName),
                inspection.Manifest.SchemaVersion,
                inspection.Manifest.IncludedFileCount);
        }
        finally
        {
            TryDeleteDirectory(stagingDir);
            OperationLock.Release();
        }
    }

    public async Task<RestoreResult> RestoreFromStoredBackupAsync(string fileName, bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        var fullPath = GetStoredBackupFilePath(fileName, isAdmin)
            ?? throw new FileNotFoundException("Gespeichertes Backup wurde nicht gefunden.");

        await using var fs = File.OpenRead(fullPath);
        return await RestoreFromStreamAsync(fs, isAdmin, ct);
    }

    public async Task<RestoreResult> RestoreFromStreamAsync(Stream zipStream, bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        await OperationLock.WaitAsync(ct);

        var stagingDir = CreateTempDirectory("restore-staging");
        var rollbackDir = CreateTempDirectory("restore-rollback");
        var swapStarted = false;

        try
        {
            var stagedZipPath = Path.Combine(stagingDir, "restore.zip");
            await using (var fs = File.Create(stagedZipPath))
            {
                await zipStream.CopyToAsync(fs, ct);
            }

            // 1. Validate archive, check Zip-Slip, verify checksum & SQLite integrity
            var inspection = await InspectZipFileCoreAsync(stagedZipPath, stagingDir, ct);
            if (!inspection.IsValid || inspection.Manifest is null)
            {
                throw new InvalidOperationException(inspection.ErrorMessage ?? "Backup-Validierung fehlgeschlagen.");
            }

            var manifest = inspection.Manifest;
            var extractedDir = Path.Combine(stagingDir, "extracted");
            var stagedDbPath = Path.Combine(extractedDir, manifest.DatabaseEntryPath.Replace('/', Path.DirectorySeparatorChar));

            // 2. Run forward-compatible schema upgrade pipeline on STAGED database BEFORE touching live DB!
            var upgraded = await UpgradeStagedDatabaseAsync(stagedDbPath, manifest.SchemaVersion, ct);

            // 3. Build logical folder remap table (supports future folder renames in App_Data)
            var folderRemap = BuildFolderRemap(manifest);

            // 4. Create Pre-Restore Rollback Snapshot of current live DB & App_Data folders
            await CreatePreRestoreRollbackSnapshotAsync(rollbackDir, ct);

            // 5. Release all SQLite connection pools and perform atomic swap
            swapStarted = true;
            SqliteConnection.ClearAllPools();

            Directory.CreateDirectory(Path.GetDirectoryName(_paths.DatabaseFilePath) ?? _paths.AppDataPath);
            DeleteSqliteSidecars(_paths.DatabaseFilePath);
            File.Copy(stagedDbPath, _paths.DatabaseFilePath, overwrite: true);

            // Replace all non-excluded App_Data subdirectories with backup files
            ClearLiveDataDirectories();
            var restoredFilesCount = CopyStagedFilesToAppData(Path.Combine(extractedDir, "files"), folderRemap);

            SqliteConnection.ClearAllPools();

            // Notify all live Blazor circuits
            _notifier.NotifyTopic("cms");
            _notifier.NotifyTopic("groups");
            _notifier.NotifyTopic("wiki");
            _notifier.NotifyTopic("chat");
            _notifier.NotifyTopic("tickets");
            _notifier.NotifyTopic("council");

            return new RestoreResult(
                RestoredFileCount: restoredFilesCount,
                SourceSchemaVersion: manifest.SchemaVersion,
                TargetSchemaVersion: DatabaseSchemaPipeline.CurrentSchemaVersion,
                SchemaWasUpgraded: upgraded);
        }
        catch
        {
            if (swapStarted)
            {
                TryRollbackFromSnapshot(rollbackDir);
            }
            throw;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            TryDeleteDirectory(stagingDir);
            TryDeleteDirectory(rollbackDir);
            OperationLock.Release();
        }
    }

    private async Task<BackupInspectionResult> InspectZipFileCoreAsync(string zipPath, string stagingDir, CancellationToken ct)
    {
        var extractedDir = Path.Combine(stagingDir, "extracted");
        Directory.CreateDirectory(extractedDir);

        BackupManifest? manifest;
        using (var archive = ZipFile.OpenRead(zipPath))
        {
            manifest = ReadManifestFromArchive(archive);
            if (manifest is null)
            {
                return new BackupInspectionResult(false, "Im Backup-Archiv fehlt eine gültige manifest.json.", null, false);
            }

            if (manifest.SchemaVersion > DatabaseSchemaPipeline.CurrentSchemaVersion)
            {
                return new BackupInspectionResult(
                    false,
                    $"Dieses Backup stammt aus einer neueren App-Version (Schema v{manifest.SchemaVersion}, aktuell unterstützt: v{DatabaseSchemaPipeline.CurrentSchemaVersion}). Bitte aktualisieren Sie zuerst die App.",
                    manifest,
                    false);
            }

            var fullExtractRoot = Path.GetFullPath(extractedDir) + Path.DirectorySeparatorChar;
            foreach (var entry in archive.Entries)
            {
                ct.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(entry.Name)) continue;

                var normalized = entry.FullName.Replace('\\', '/');
                if (normalized.StartsWith('/') || normalized.Contains(".."))
                {
                    return new BackupInspectionResult(false, $"Unsicherer Pfad im Backup-Archiv erkannt: {entry.FullName}", manifest, false);
                }

                var destinationPath = Path.GetFullPath(Path.Combine(extractedDir, normalized));
                if (!destinationPath.StartsWith(fullExtractRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return new BackupInspectionResult(false, $"Unsicherer Pfad im Backup-Archiv erkannt: {entry.FullName}", manifest, false);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                entry.ExtractToFile(destinationPath, overwrite: true);
            }
        }

        var dbEntryRel = string.IsNullOrWhiteSpace(manifest.DatabaseEntryPath) ? "database/gemeinde.db" : manifest.DatabaseEntryPath;
        var stagedDbPath = Path.Combine(extractedDir, dbEntryRel.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(stagedDbPath))
        {
            return new BackupInspectionResult(false, "Im Backup-Archiv fehlt die Datenbankdatei (database/gemeinde.db).", manifest, false);
        }

        if (!string.IsNullOrWhiteSpace(manifest.DatabaseSha256))
        {
            var actualHash = await ComputeSha256Async(stagedDbPath, ct);
            if (!string.Equals(actualHash, manifest.DatabaseSha256, StringComparison.OrdinalIgnoreCase))
            {
                return new BackupInspectionResult(false, "Die Prüfsumme (SHA-256) der Datenbank stimmt nicht überein – das Archiv ist möglicherweise beschädigt.", manifest, false);
            }
        }

        var integrityOk = await CheckSqliteIntegrityAsync(stagedDbPath, ct);
        if (!integrityOk)
        {
            return new BackupInspectionResult(false, "Die SQLite-Datenbank im Backup hat die Integritätsprüfung nicht bestanden.", manifest, false);
        }

        var requiresUpgrade = manifest.SchemaVersion < DatabaseSchemaPipeline.CurrentSchemaVersion;
        return new BackupInspectionResult(true, null, manifest, requiresUpgrade);
    }

    private static async Task<bool> CheckSqliteIntegrityAsync(string dbPath, CancellationToken ct)
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = dbPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        await using var conn = new SqliteConnection(cs);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA integrity_check;";
        var res = (await cmd.ExecuteScalarAsync(ct))?.ToString();
        return string.Equals(res, "ok", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<bool> UpgradeStagedDatabaseAsync(string stagedDbPath, int sourceSchemaVersion, CancellationToken ct)
    {
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = stagedDbPath,
            ForeignKeys = true,
            Pooling = false
        }.ToString();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(cs)
            .Options;

        await using var stagedDb = new ApplicationDbContext(options);
        await DatabaseSchemaPipeline.EnsureAllSchemasUpToDateAsync(stagedDb, sourceSchemaVersion, ct);
        return sourceSchemaVersion < DatabaseSchemaPipeline.CurrentSchemaVersion;
    }

    private static async Task CreateConsistentSqliteSnapshotAsync(string sourceDbPath, string destinationDbPath, CancellationToken ct)
    {
        var srcCs = new SqliteConnectionStringBuilder { DataSource = sourceDbPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        var dstCs = new SqliteConnectionStringBuilder { DataSource = destinationDbPath, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false }.ToString();

        await using var source = new SqliteConnection(srcCs);
        await using var destination = new SqliteConnection(dstCs);
        await source.OpenAsync(ct);
        await destination.OpenAsync(ct);

        source.BackupDatabase(destination);
    }

    private List<(string FullPath, string RelativePath)> CollectAppDataFiles()
    {
        var files = new List<(string, string)>();
        if (!Directory.Exists(_paths.AppDataPath)) return files;

        foreach (var dir in Directory.GetDirectories(_paths.AppDataPath))
        {
            var dirName = Path.GetFileName(dir);
            if (ExcludedAppDataDirectories.Contains(dirName)) continue;

            foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(_paths.AppDataPath, file);
                files.Add((file, rel));
            }
        }

        return files;
    }

    private static Dictionary<string, string> BuildFolderRemap(BackupManifest manifest)
    {
        var remap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (logicalKey, backupFolderName) in manifest.FileRoots)
        {
            if (string.IsNullOrWhiteSpace(backupFolderName)) continue;
            if (CurrentLogicalFileRoots.TryGetValue(logicalKey, out var currentFolderName)
                && !string.Equals(backupFolderName, currentFolderName, StringComparison.OrdinalIgnoreCase))
            {
                remap[backupFolderName.Trim('/')] = currentFolderName.Trim('/');
            }
        }
        return remap;
    }

    private async Task CreatePreRestoreRollbackSnapshotAsync(string rollbackDir, CancellationToken ct)
    {
        Directory.CreateDirectory(rollbackDir);
        if (File.Exists(_paths.DatabaseFilePath))
        {
            var rbDb = Path.Combine(rollbackDir, "gemeinde.db");
            await CreateConsistentSqliteSnapshotAsync(_paths.DatabaseFilePath, rbDb, ct);
        }

        var rbFiles = Path.Combine(rollbackDir, "files");
        Directory.CreateDirectory(rbFiles);
        foreach (var (fullPath, relPath) in CollectAppDataFiles())
        {
            var dst = Path.Combine(rbFiles, relPath);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(fullPath, dst, overwrite: true);
        }
    }

    private void TryRollbackFromSnapshot(string rollbackDir)
    {
        try
        {
            SqliteConnection.ClearAllPools();
            var rbDb = Path.Combine(rollbackDir, "gemeinde.db");
            if (File.Exists(rbDb))
            {
                DeleteSqliteSidecars(_paths.DatabaseFilePath);
                File.Copy(rbDb, _paths.DatabaseFilePath, overwrite: true);
            }

            ClearLiveDataDirectories();
            var rbFiles = Path.Combine(rollbackDir, "files");
            if (Directory.Exists(rbFiles))
            {
                CopyStagedFilesToAppData(rbFiles, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
            }
        }
        catch
        {
            // Best-effort rollback
        }
    }

    private void ClearLiveDataDirectories()
    {
        if (!Directory.Exists(_paths.AppDataPath)) return;
        foreach (var dir in Directory.GetDirectories(_paths.AppDataPath))
        {
            var dirName = Path.GetFileName(dir);
            if (ExcludedAppDataDirectories.Contains(dirName)) continue;
            Directory.Delete(dir, recursive: true);
        }
    }

    private int CopyStagedFilesToAppData(string stagedFilesRoot, Dictionary<string, string> folderRemap)
    {
        if (!Directory.Exists(stagedFilesRoot)) return 0;

        var count = 0;
        foreach (var srcFile in Directory.GetFiles(stagedFilesRoot, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(stagedFilesRoot, srcFile).Replace('\\', '/');
            var parts = rel.Split('/', 2);
            if (parts.Length == 0 || ExcludedAppDataDirectories.Contains(parts[0])) continue;

            if (folderRemap.TryGetValue(parts[0], out var mappedRoot))
            {
                rel = parts.Length > 1 ? $"{mappedRoot}/{parts[1]}" : mappedRoot;
            }

            var dstPath = Path.Combine(_paths.AppDataPath, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dstPath)!);
            File.Copy(srcFile, dstPath, overwrite: true);
            count++;
        }

        return count;
    }

    private void EnforceRetentionLimit()
    {
        var max = GetMaxStoredBackups();
        if (!Directory.Exists(_paths.BackupsDirectory)) return;

        var files = new DirectoryInfo(_paths.BackupsDirectory)
            .GetFiles("*.zip")
            .OrderByDescending(f => f.CreationTimeUtc)
            .ThenByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = max; i < files.Count; i++)
        {
            try { files[i].Delete(); } catch { /* ignore */ }
        }
    }

    private static BackupManifest? ReadManifestFromArchive(ZipArchive archive)
    {
        var entry = archive.GetEntry("manifest.json");
        if (entry is null) return null;
        using var stream = entry.Open();
        return JsonSerializer.Deserialize<BackupManifest>(stream, JsonOptions);
    }

    private static void DeleteSqliteSidecars(string dbPath)
    {
        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            var sidecar = dbPath + suffix;
            if (File.Exists(sidecar))
            {
                try { File.Delete(sidecar); } catch { /* ignore */ }
            }
        }
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct)
    {
        await using var fs = File.OpenRead(filePath);
        var hash = await SHA256.HashDataAsync(fs, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private string CreateTempDirectory(string prefix)
    {
        var dir = Path.Combine(_paths.AppDataPath, "tmp", $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup lock
        }
    }

    private static void EnsureAdmin(bool isAdmin)
    {
        if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Backup und Restore sind ausschließlich für Admins erlaubt.");
        }
    }
}
