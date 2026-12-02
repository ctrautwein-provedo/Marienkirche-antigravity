using System.Text;
using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed class CouncilService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly ParishLiveNotifier _notifier;

    public CouncilService(IDbContextFactory<ApplicationDbContext> dbFactory, ParishLiveNotifier notifier)
    {
        _dbFactory = dbFactory;
        _notifier = notifier;
    }

    public async Task<IReadOnlyList<ApplicationUser>> GetCouncilMembersAsync(bool canAccessKirchenvorstand, CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var kvUserIds = await (
            from ur in db.UserRoles
            join r in db.Roles on ur.RoleId equals r.Id
            where r.Name == AppRoles.Kirchenvorstand || r.Name == AppRoles.Admin
            select ur.UserId
        ).Distinct().ToListAsync(ct);

        return await db.Users
            .Where(u => u.IsActive && kvUserIds.Contains(u.Id))
            .OrderBy(u => u.DisplayName)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CouncilMeeting>> GetAllMeetingsAsync(bool canAccessKirchenvorstand, CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        return await db.CouncilMeetings
            .Include(m => m.MinuteTakerUser)
            .Include(m => m.DevotionUser)
            .Include(m => m.DraftUpdatedByUser)
            .Include(m => m.ProtocolApprovedByUser)
            .OrderByDescending(m => m.StartLocal)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CouncilMeeting>> GetUpcomingMeetingsAsync(
        bool canAccessKirchenvorstand,
        DateTime? fromLocal = null,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var cutoff = fromLocal ?? DateTime.Today.AddDays(-1);

        return await db.CouncilMeetings
            .Include(m => m.MinuteTakerUser)
            .Include(m => m.DevotionUser)
            .Include(m => m.DraftUpdatedByUser)
            .Include(m => m.ProtocolApprovedByUser)
            .Where(m => m.StartLocal >= cutoff)
            .OrderBy(m => m.StartLocal)
            .ToListAsync(ct);
    }

    public async Task<CouncilMeeting?> GetMeetingByIdAsync(int meetingId, bool canAccessKirchenvorstand, CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        return await db.CouncilMeetings
            .Include(m => m.MinuteTakerUser)
            .Include(m => m.DevotionUser)
            .Include(m => m.DraftUpdatedByUser)
            .Include(m => m.ProtocolApprovedByUser)
            .Include(m => m.CreatedByUser)
            .Include(m => m.ProtocolRevisions.OrderByDescending(r => r.EditedAtUtc))
                .ThenInclude(r => r.EditedByUser)
            .FirstOrDefaultAsync(m => m.Id == meetingId, ct);
    }

    public async Task<IReadOnlyList<CouncilMeeting>> GetApprovedProtocolsAsync(bool canAccessKirchenvorstand, CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        return await db.CouncilMeetings
            .Include(m => m.MinuteTakerUser)
            .Include(m => m.DevotionUser)
            .Include(m => m.ProtocolApprovedByUser)
            .Where(m => m.ProtocolStatus == CouncilProtocolStatus.Approved)
            .OrderByDescending(m => m.StartLocal)
            .ToListAsync(ct);
    }

    public async Task<CouncilMeeting> CreateOrUpdateMeetingAsync(
        int? meetingId,
        string title,
        DateTime startLocal,
        DateTime endLocal,
        string location,
        string? agendaMarkdown,
        string? notes,
        string? minuteTakerUserId,
        string? devotionUserId,
        string? devotionTopic,
        string currentUserId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Bitte einen Sitzungstitel angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        CouncilMeeting entity;
        if (meetingId.HasValue)
        {
            entity = await db.CouncilMeetings.FindAsync([meetingId.Value], ct)
                ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");
        }
        else
        {
            entity = new CouncilMeeting
            {
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = currentUserId
            };
            db.CouncilMeetings.Add(entity);
        }

        entity.Title = title.Trim();
        entity.StartLocal = startLocal;
        entity.EndLocal = endLocal > startLocal ? endLocal : startLocal.AddHours(2);
        entity.Location = string.IsNullOrWhiteSpace(location) ? "Pfarrhaus, Dorstigstraße 5" : location.Trim();
        entity.AgendaMarkdown = string.IsNullOrWhiteSpace(agendaMarkdown) ? null : agendaMarkdown.Trim();
        entity.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        entity.MinuteTakerUserId = string.IsNullOrWhiteSpace(minuteTakerUserId) ? null : minuteTakerUserId;
        entity.DevotionUserId = string.IsNullOrWhiteSpace(devotionUserId) ? null : devotionUserId;
        entity.DevotionTopic = string.IsNullOrWhiteSpace(devotionTopic) ? null : devotionTopic.Trim();

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
        return entity;
    }

    public async Task DeleteMeetingAsync(
        int meetingId,
        bool canAccessKirchenvorstand,
        string? contentRootPath = null,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.CouncilMeetings.FindAsync([meetingId], ct);
        if (entity is null) return;

        var filesToDelete = new[] { entity.DraftProtocolFileName, entity.ApprovedProtocolFileName };
        db.CouncilMeetings.Remove(entity);
        await db.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(contentRootPath))
        {
            foreach (var fileName in filesToDelete)
            {
                DeleteStoredProtocolFile(contentRootPath, fileName);
            }
        }

        _notifier.NotifyCouncilChanged();
    }

    public async Task ClaimTaskAsync(
        int meetingId,
        CouncilTaskType taskType,
        string userId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings.FindAsync([meetingId], ct)
            ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");

        if (taskType == CouncilTaskType.Protokollant)
        {
            if (!string.IsNullOrEmpty(meeting.MinuteTakerUserId) && meeting.MinuteTakerUserId != userId)
            {
                throw new InvalidOperationException("Die Aufgabe Protokollant wurde bereits von einem anderen KV-Mitglied übernommen.");
            }
            meeting.MinuteTakerUserId = userId;
        }
        else
        {
            if (!string.IsNullOrEmpty(meeting.DevotionUserId) && meeting.DevotionUserId != userId)
            {
                throw new InvalidOperationException("Die Andacht wurde bereits von einem anderen KV-Mitglied übernommen.");
            }
            meeting.DevotionUserId = userId;
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task ReleaseTaskAsync(
        int meetingId,
        CouncilTaskType taskType,
        string userId,
        bool isAdmin,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings.FindAsync([meetingId], ct)
            ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");

        if (taskType == CouncilTaskType.Protokollant)
        {
            if (!isAdmin && meeting.MinuteTakerUserId != userId)
            {
                throw new UnauthorizedAccessException("Sie können nur Ihre eigene Übernahme als Protokollant freigeben.");
            }
            meeting.MinuteTakerUserId = null;
        }
        else
        {
            if (!isAdmin && meeting.DevotionUserId != userId)
            {
                throw new UnauthorizedAccessException("Sie können nur Ihre eigene Übernahme für die Andacht freigeben.");
            }
            meeting.DevotionUserId = null;
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task AssignTaskAsync(
        int meetingId,
        CouncilTaskType taskType,
        string? assignedUserId,
        string? devotionTopic,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings.FindAsync([meetingId], ct)
            ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");

        var normalizedUserId = string.IsNullOrWhiteSpace(assignedUserId) ? null : assignedUserId;
        if (taskType == CouncilTaskType.Protokollant)
        {
            meeting.MinuteTakerUserId = normalizedUserId;
        }
        else
        {
            meeting.DevotionUserId = normalizedUserId;
            meeting.DevotionTopic = string.IsNullOrWhiteSpace(devotionTopic) ? null : devotionTopic.Trim();
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task CreateDraftFromAgendaAsync(
        int meetingId,
        string userId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings
            .Include(m => m.MinuteTakerUser)
            .Include(m => m.DevotionUser)
            .FirstOrDefaultAsync(m => m.Id == meetingId, ct)
            ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");

        if (meeting.ProtocolStatus == CouncilProtocolStatus.Approved)
        {
            throw new InvalidOperationException("Das Protokoll ist bereits abgenommen. Bitte setzen Sie es ggf. zuerst wieder in den Entwurf zurück.");
        }

        var sb = new StringBuilder();
        sb.AppendLine($"## Vorläufiges Protokoll: {meeting.Title}");
        sb.AppendLine();
        sb.AppendLine($"**Datum:** {meeting.StartLocal:dddd, dd.MM.yyyy}  ");
        sb.AppendLine($"**Zeit:** {meeting.StartLocal:HH:mm} – {meeting.EndLocal:HH:mm} Uhr  ");
        sb.AppendLine($"**Ort:** {meeting.Location}  ");
        sb.AppendLine($"**Andacht:** {meeting.DevotionUser?.DisplayName ?? "noch offen"}{(string.IsNullOrWhiteSpace(meeting.DevotionTopic) ? "" : $" ({meeting.DevotionTopic})")}  ");
        sb.AppendLine($"**Protokollführung:** {meeting.MinuteTakerUser?.DisplayName ?? "noch offen"}  ");
        sb.AppendLine();
        sb.AppendLine("### Tagesordnung & Beratungsverlauf");
        if (!string.IsNullOrWhiteSpace(meeting.AgendaMarkdown))
        {
            sb.AppendLine(meeting.AgendaMarkdown.Trim());
        }
        else
        {
            sb.AppendLine("1. Begrüßung, Andacht und Feststellung der Beschlussfähigkeit");
            sb.AppendLine("2. Abnahme des Protokolls der letzten Sitzung");
            sb.AppendLine("3. Beratungen und Beschlüsse");
            sb.AppendLine("4. Sonstiges & nächster Sitzungstermin");
        }
        sb.AppendLine();
        sb.AppendLine("### Beschlüsse & Aufgaben");
        sb.AppendLine("- *(Hier Beschlüsse, Abstimmungsergebnisse und Aufgaben ergänzen)*");

        var draft = sb.ToString().Trim();
        meeting.DraftProtocolMarkdown = draft;
        meeting.ProtocolStatus = CouncilProtocolStatus.Draft;
        meeting.DraftUpdatedAtUtc = DateTime.UtcNow;
        meeting.DraftUpdatedByUserId = userId;

        db.CouncilProtocolRevisions.Add(new CouncilProtocolRevision
        {
            CouncilMeetingId = meeting.Id,
            MarkdownContent = draft,
            Summary = "Vorläufiges Protokoll aus Tagesordnung erzeugt",
            IsApprovalSnapshot = false,
            EditedAtUtc = DateTime.UtcNow,
            EditedByUserId = userId
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task SaveDraftProtocolAsync(
        int meetingId,
        string markdownContent,
        string? revisionSummary,
        string userId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings.FindAsync([meetingId], ct)
            ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");

        if (meeting.ProtocolStatus == CouncilProtocolStatus.Approved)
        {
            throw new InvalidOperationException("Ein abgenommenes Protokoll kann nicht direkt überschrieben werden. Bitte zuerst in den vorläufigen Entwurf zurücksetzen.");
        }

        meeting.DraftProtocolMarkdown = markdownContent;
        meeting.ProtocolStatus = CouncilProtocolStatus.Draft;
        meeting.DraftUpdatedAtUtc = DateTime.UtcNow;
        meeting.DraftUpdatedByUserId = userId;

        db.CouncilProtocolRevisions.Add(new CouncilProtocolRevision
        {
            CouncilMeetingId = meeting.Id,
            MarkdownContent = markdownContent,
            Summary = string.IsNullOrWhiteSpace(revisionSummary) ? "Vorläufiges Protokoll gespeichert" : revisionSummary.Trim(),
            IsApprovalSnapshot = false,
            EditedAtUtc = DateTime.UtcNow,
            EditedByUserId = userId
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task RestoreDraftRevisionAsync(
        int revisionId,
        string userId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rev = await db.CouncilProtocolRevisions
            .Include(r => r.CouncilMeeting)
            .FirstOrDefaultAsync(r => r.Id == revisionId, ct)
            ?? throw new InvalidOperationException("Protokoll-Version nicht gefunden.");

        if (rev.CouncilMeeting.ProtocolStatus == CouncilProtocolStatus.Approved)
        {
            throw new InvalidOperationException("Ein abgenommenes Protokoll kann erst nach Rücksetzung in den Entwurf geändert werden.");
        }

        rev.CouncilMeeting.DraftProtocolMarkdown = rev.MarkdownContent;
        rev.CouncilMeeting.ProtocolStatus = CouncilProtocolStatus.Draft;
        rev.CouncilMeeting.DraftUpdatedAtUtc = DateTime.UtcNow;
        rev.CouncilMeeting.DraftUpdatedByUserId = userId;

        db.CouncilProtocolRevisions.Add(new CouncilProtocolRevision
        {
            CouncilMeetingId = rev.CouncilMeetingId,
            MarkdownContent = rev.MarkdownContent,
            Summary = $"Stand vom {rev.EditedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm} wiederhergestellt",
            IsApprovalSnapshot = false,
            EditedAtUtc = DateTime.UtcNow,
            EditedByUserId = userId
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task SetDraftProtocolFileAsync(
        int meetingId,
        string? storedFileName,
        string? originalFileName,
        string userId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings.FindAsync([meetingId], ct)
            ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");

        if (meeting.ProtocolStatus == CouncilProtocolStatus.Approved)
        {
            throw new InvalidOperationException("Das Protokoll ist bereits abgenommen.");
        }

        meeting.DraftProtocolFileName = string.IsNullOrWhiteSpace(storedFileName) ? null : storedFileName.Trim();
        meeting.DraftProtocolOriginalFileName = string.IsNullOrWhiteSpace(originalFileName) ? null : originalFileName.Trim();
        if (!string.IsNullOrWhiteSpace(meeting.DraftProtocolFileName) && meeting.ProtocolStatus == CouncilProtocolStatus.None)
        {
            meeting.ProtocolStatus = CouncilProtocolStatus.Draft;
        }
        meeting.DraftUpdatedAtUtc = DateTime.UtcNow;
        meeting.DraftUpdatedByUserId = userId;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task ApproveProtocolAsync(
        int meetingId,
        DateOnly approvedOn,
        string? approvalNumber,
        string? approvedInMeetingNote,
        string? approvedFileName,
        string? approvedOriginalFileName,
        string userId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings.FindAsync([meetingId], ct)
            ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");

        var effectiveFile = !string.IsNullOrWhiteSpace(approvedFileName)
            ? approvedFileName.Trim()
            : meeting.DraftProtocolFileName;
        var effectiveOriginalFile = !string.IsNullOrWhiteSpace(approvedFileName)
            ? approvedOriginalFileName?.Trim()
            : meeting.DraftProtocolOriginalFileName;

        if (string.IsNullOrWhiteSpace(meeting.DraftProtocolMarkdown) && string.IsNullOrWhiteSpace(effectiveFile))
        {
            throw new InvalidOperationException("Vor der Abnahme muss ein vorläufiges Protokoll (Text oder Datei) vorliegen.");
        }

        var approvedText = string.IsNullOrWhiteSpace(meeting.DraftProtocolMarkdown) ? null : meeting.DraftProtocolMarkdown;
        meeting.ApprovedProtocolMarkdown = approvedText;
        meeting.ApprovedProtocolFileName = effectiveFile;
        meeting.ApprovedProtocolOriginalFileName = effectiveOriginalFile;
        meeting.ProtocolApprovedOn = approvedOn;
        meeting.ApprovalNumber = string.IsNullOrWhiteSpace(approvalNumber) ? null : approvalNumber.Trim();
        meeting.ApprovedInMeetingNote = string.IsNullOrWhiteSpace(approvedInMeetingNote) ? null : approvedInMeetingNote.Trim();
        meeting.ProtocolApprovedByUserId = userId;
        meeting.ProtocolApprovedAtUtc = DateTime.UtcNow;
        meeting.ProtocolStatus = CouncilProtocolStatus.Approved;

        db.CouncilProtocolRevisions.Add(new CouncilProtocolRevision
        {
            CouncilMeetingId = meeting.Id,
            MarkdownContent = approvedText ?? $"[Abgenommenes Dateiprotokoll: {effectiveOriginalFile ?? effectiveFile}]",
            Summary = $"Protokoll abgenommen{(string.IsNullOrWhiteSpace(meeting.ApprovalNumber) ? "" : $" ({meeting.ApprovalNumber})")}",
            IsApprovalSnapshot = true,
            EditedAtUtc = DateTime.UtcNow,
            EditedByUserId = userId
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task UpdateApprovedProtocolMetadataAsync(
        int meetingId,
        DateOnly approvedOn,
        string? approvalNumber,
        string? approvedInMeetingNote,
        string? approvedFileName,
        string? approvedOriginalFileName,
        bool clearFile,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings.FindAsync([meetingId], ct)
            ?? throw new InvalidOperationException("Abgenommenes Protokoll nicht gefunden.");

        if (meeting.ProtocolStatus != CouncilProtocolStatus.Approved)
        {
            throw new InvalidOperationException("Nur abgenommene Protokolle können hier bearbeitet werden.");
        }

        meeting.ProtocolApprovedOn = approvedOn;
        meeting.ApprovalNumber = string.IsNullOrWhiteSpace(approvalNumber) ? null : approvalNumber.Trim();
        meeting.ApprovedInMeetingNote = string.IsNullOrWhiteSpace(approvedInMeetingNote) ? null : approvedInMeetingNote.Trim();

        if (clearFile)
        {
            meeting.ApprovedProtocolFileName = null;
            meeting.ApprovedProtocolOriginalFileName = null;
        }
        else if (!string.IsNullOrWhiteSpace(approvedFileName))
        {
            meeting.ApprovedProtocolFileName = approvedFileName.Trim();
            meeting.ApprovedProtocolOriginalFileName = approvedOriginalFileName?.Trim();
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task ReopenProtocolToDraftAsync(
        int meetingId,
        string? reason,
        string userId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = await db.CouncilMeetings.FindAsync([meetingId], ct)
            ?? throw new InvalidOperationException("Kirchenvorstandssitzung nicht gefunden.");

        if (meeting.ProtocolStatus != CouncilProtocolStatus.Approved)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(meeting.DraftProtocolMarkdown) && !string.IsNullOrWhiteSpace(meeting.ApprovedProtocolMarkdown))
        {
            meeting.DraftProtocolMarkdown = meeting.ApprovedProtocolMarkdown;
        }

        meeting.ProtocolStatus = CouncilProtocolStatus.Draft;
        meeting.DraftUpdatedAtUtc = DateTime.UtcNow;
        meeting.DraftUpdatedByUserId = userId;

        db.CouncilProtocolRevisions.Add(new CouncilProtocolRevision
        {
            CouncilMeetingId = meeting.Id,
            MarkdownContent = meeting.DraftProtocolMarkdown ?? "",
            Summary = string.IsNullOrWhiteSpace(reason)
                ? "Abnahme zurückgesetzt – wieder im vorläufigen Entwurf"
                : $"Zurück in Entwurf: {reason.Trim()}",
            IsApprovalSnapshot = false,
            EditedAtUtc = DateTime.UtcNow,
            EditedByUserId = userId
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
    }

    public async Task<CouncilMeeting> ArchiveExternalApprovedProtocolAsync(
        string title,
        DateTime meetingDateLocal,
        string location,
        string? minuteTakerUserId,
        string? devotionUserId,
        DateOnly approvedOn,
        string? approvalNumber,
        string? approvedInMeetingNote,
        string? protocolMarkdown,
        string? approvedFileName,
        string? approvedOriginalFileName,
        string userId,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Bitte einen Sitzungstitel angeben.");
        }
        if (string.IsNullOrWhiteSpace(protocolMarkdown) && string.IsNullOrWhiteSpace(approvedFileName))
        {
            throw new ArgumentException("Bitte mindestens einen Protokolltext oder eine Protokolldatei angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var meeting = new CouncilMeeting
        {
            Title = title.Trim(),
            StartLocal = meetingDateLocal,
            EndLocal = meetingDateLocal.AddHours(2),
            Location = string.IsNullOrWhiteSpace(location) ? "Pfarrhaus, Dorstigstraße 5" : location.Trim(),
            MinuteTakerUserId = string.IsNullOrWhiteSpace(minuteTakerUserId) ? null : minuteTakerUserId,
            DevotionUserId = string.IsNullOrWhiteSpace(devotionUserId) ? null : devotionUserId,
            ProtocolStatus = CouncilProtocolStatus.Approved,
            DraftProtocolMarkdown = string.IsNullOrWhiteSpace(protocolMarkdown) ? null : protocolMarkdown.Trim(),
            ApprovedProtocolMarkdown = string.IsNullOrWhiteSpace(protocolMarkdown) ? null : protocolMarkdown.Trim(),
            ApprovedProtocolFileName = string.IsNullOrWhiteSpace(approvedFileName) ? null : approvedFileName.Trim(),
            ApprovedProtocolOriginalFileName = string.IsNullOrWhiteSpace(approvedOriginalFileName) ? null : approvedOriginalFileName.Trim(),
            ProtocolApprovedOn = approvedOn,
            ApprovalNumber = string.IsNullOrWhiteSpace(approvalNumber) ? null : approvalNumber.Trim(),
            ApprovedInMeetingNote = string.IsNullOrWhiteSpace(approvedInMeetingNote) ? null : approvedInMeetingNote.Trim(),
            ProtocolApprovedByUserId = userId,
            ProtocolApprovedAtUtc = DateTime.UtcNow,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };

        db.CouncilMeetings.Add(meeting);
        await db.SaveChangesAsync(ct);

        db.CouncilProtocolRevisions.Add(new CouncilProtocolRevision
        {
            CouncilMeetingId = meeting.Id,
            MarkdownContent = meeting.ApprovedProtocolMarkdown ?? $"[Archivierte Datei: {meeting.ApprovedProtocolOriginalFileName ?? meeting.ApprovedProtocolFileName}]",
            Summary = $"Abgenommenes Protokoll archiviert{(string.IsNullOrWhiteSpace(meeting.ApprovalNumber) ? "" : $" ({meeting.ApprovalNumber})")}",
            IsApprovalSnapshot = true,
            EditedAtUtc = DateTime.UtcNow,
            EditedByUserId = userId
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyCouncilChanged();
        return meeting;
    }

    public async Task<(string StoredFileName, string OriginalFileName)> SaveProtocolFileAsync(
        Stream content,
        string originalFileName,
        string contentRootPath,
        bool canAccessKirchenvorstand,
        CancellationToken ct = default)
    {
        EnsureAccess(canAccessKirchenvorstand);
        var cleanName = Path.GetFileName(originalFileName);
        var ext = Path.GetExtension(cleanName).ToLowerInvariant();
        string[] allowedExtensions = [".pdf", ".docx", ".odt", ".md", ".txt"];
        if (!allowedExtensions.Contains(ext))
        {
            throw new InvalidOperationException("Erlaubte Dateiformate für Protokolle sind: PDF, DOCX, ODT, MD oder TXT.");
        }

        var dir = Path.Combine(contentRootPath, "App_Data", "kv-protokolle");
        Directory.CreateDirectory(dir);

        var storedName = $"kv-protokoll-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..8]}{ext}";
        var fullPath = Path.Combine(dir, storedName);

        await using var fileStream = File.Create(fullPath);
        await content.CopyToAsync(fileStream, ct);

        return (storedName, cleanName);
    }

    public static void DeleteStoredProtocolFile(string contentRootPath, string? storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName)) return;
        var safeName = Path.GetFileName(storedFileName);
        if (string.IsNullOrWhiteSpace(safeName)) return;
        var fullPath = Path.Combine(contentRootPath, "App_Data", "kv-protokolle", safeName);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }

    private static void EnsureAccess(bool canAccessKirchenvorstand)
    {
        if (!canAccessKirchenvorstand)
        {
            throw new UnauthorizedAccessException("Dieser Bereich ist ausschließlich für den Kirchenvorstand freigegeben.");
        }
    }
}
