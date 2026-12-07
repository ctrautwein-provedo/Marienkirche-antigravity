using System.Net;
using System.Text;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed record TicketAssignableUser(string Id, string DisplayName, string Email);
public sealed record TicketAssignableGroup(int Id, string Name);
public sealed record TicketAssignableTargets(
    IReadOnlyList<TicketAssignableUser> Users,
    IReadOnlyList<TicketAssignableGroup> Groups);

public sealed record TicketCountBucket(string Key, string Label, int Count);

public sealed record TicketDashboardStats(
    int TotalVisible,
    int TotalActive,
    int OpenCount,
    int AcceptedCount,
    int InProgressCount,
    int WaitingCount,
    int ClosedCount,
    int ClosedLast30Days,
    int OverdueCount,
    int UnassignedActiveCount,
    double? AverageResolutionDays,
    IReadOnlyList<TicketCountBucket> ByStatus,
    IReadOnlyList<TicketCountBucket> ByType,
    IReadOnlyList<TicketCountBucket> ByPriority,
    IReadOnlyList<SupportTicket> OverdueTickets,
    IReadOnlyList<SupportTicket> UnassignedTickets);

public sealed record MyDashboardTickets(
    IReadOnlyList<SupportTicket> AssignedToMe,
    IReadOnlyList<SupportTicket> CreatedByMe);

public sealed class TicketService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly ParishLiveNotifier _notifier;
    private readonly EmailNotificationService? _emailService;

    public TicketService(
        IDbContextFactory<ApplicationDbContext> dbFactory,
        ParishLiveNotifier notifier,
        EmailNotificationService? emailService = null)
    {
        _dbFactory = dbFactory;
        _notifier = notifier;
        _emailService = emailService;
    }

    public async Task<IReadOnlyList<SupportTicket>> GetTicketsAsync(
        string? onlyCreatedByUserId = null,
        TicketType? type = null,
        TicketStatus? status = null,
        TicketPriority? priority = null,
        string? viewerUserId = null,
        bool viewerIsAdmin = true,
        string? assignmentFilter = null,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var viewerGroupIds = await GetActiveGroupIdsAsync(db, viewerUserId, ct);

        var query = db.SupportTickets
            .AsNoTracking()
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.AssignedToGroup)
            .Include(t => t.Comments)
            .Include(t => t.ChecklistItems)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(onlyCreatedByUserId))
        {
            query = query.Where(t => t.CreatedByUserId == onlyCreatedByUserId);
        }
        if (type.HasValue)
        {
            query = query.Where(t => t.Type == type.Value);
        }
        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status.Value);
        }
        if (priority.HasValue)
        {
            query = query.Where(t => t.Priority == priority.Value);
        }

        var tickets = await query
            .OrderBy(t => t.Status == TicketStatus.Closed || t.Status == TicketStatus.Rejected ? 1 : 0)
            .ThenByDescending(t => t.Priority)
            .ThenBy(t => t.DueDateUtc.HasValue ? 0 : 1)
            .ThenBy(t => t.DueDateUtc)
            .ThenByDescending(t => t.UpdatedAtUtc)
            .ToListAsync(ct);

        IEnumerable<SupportTicket> filtered = tickets;
        if (!string.IsNullOrWhiteSpace(viewerUserId) && !viewerIsAdmin)
        {
            filtered = filtered.Where(t => CanUserViewTicket(t, viewerUserId, isAdmin: false, viewerGroupIds));
        }

        if (!string.IsNullOrWhiteSpace(assignmentFilter) && !string.IsNullOrWhiteSpace(viewerUserId))
        {
            filtered = assignmentFilter switch
            {
                "assigned" => filtered.Where(t => IsAssignedToUserOrGroup(t, viewerUserId, viewerGroupIds)),
                "mine" => filtered.Where(t => string.Equals(t.CreatedByUserId, viewerUserId, StringComparison.Ordinal)),
                "unassigned" => filtered.Where(t => string.IsNullOrEmpty(t.AssignedToUserId) && !t.AssignedToGroupId.HasValue),
                _ => filtered
            };
        }

        return filtered.ToList();
    }

    public async Task<SupportTicket?> GetTicketDetailsAsync(
        int ticketId,
        string? viewerUserId = null,
        bool viewerIsAdmin = true,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets
            .AsNoTracking()
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.AssignedToGroup)
            .Include(t => t.StatusUpdatedByUser)
            .Include(t => t.ChecklistItems.OrderBy(i => i.SortOrder).ThenBy(i => i.Id))
                .ThenInclude(i => i.CompletedByUser)
            .Include(t => t.Comments.OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id))
                .ThenInclude(c => c.AuthorUser)
            .Include(t => t.Comments)
                .ThenInclude(c => c.ParentComment)
                    .ThenInclude(p => p!.AuthorUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

        if (ticket is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(viewerUserId) && !viewerIsAdmin)
        {
            var viewerGroupIds = await GetActiveGroupIdsAsync(db, viewerUserId, ct);
            if (!CanUserViewTicket(ticket, viewerUserId, isAdmin: false, viewerGroupIds))
            {
                throw new UnauthorizedAccessException("Dieses Ticket ist vertraulich und nur für Beteiligte sichtbar.");
            }
        }

        return ticket;
    }

    public async Task<TicketDashboardStats> GetDashboardStatsAsync(
        string viewerUserId,
        bool viewerIsAdmin,
        CancellationToken ct = default)
    {
        var visible = await GetTicketsAsync(
            viewerUserId: viewerUserId,
            viewerIsAdmin: viewerIsAdmin,
            ct: ct);

        var now = DateTime.UtcNow;
        var active = visible.Where(t => !IsFinished(t.Status)).ToList();
        var closed = visible.Where(t => t.Status == TicketStatus.Closed).ToList();
        var closedLast30 = closed.Count(t => (t.ClosedAtUtc ?? t.UpdatedAtUtc) >= now.AddDays(-30));

        var overdue = active
            .Where(t => IsOverdue(t, now))
            .OrderBy(t => t.DueDateUtc)
            .ThenByDescending(t => t.Priority)
            .ToList();

        var unassigned = active
            .Where(t => string.IsNullOrEmpty(t.AssignedToUserId) && !t.AssignedToGroupId.HasValue)
            .OrderByDescending(t => t.Priority)
            .ThenBy(t => t.CreatedAtUtc)
            .ToList();

        double? avgDays = null;
        var resolvedDurations = closed
            .Where(t => t.ClosedAtUtc.HasValue && t.ClosedAtUtc.Value >= t.CreatedAtUtc)
            .Select(t => (t.ClosedAtUtc!.Value - t.CreatedAtUtc).TotalDays)
            .ToList();
        if (resolvedDurations.Count > 0)
        {
            avgDays = Math.Round(resolvedDurations.Average(), 1);
        }

        var byStatus = new List<TicketCountBucket>
        {
            new("open", "Neu / Offen", visible.Count(t => t.Status == TicketStatus.Open)),
            new("accepted", "Angenommen", visible.Count(t => t.Status == TicketStatus.Accepted)),
            new("inprogress", "In Bearbeitung", visible.Count(t => t.Status == TicketStatus.InProgress)),
            new("waiting", "Rückfrage / Wartend", visible.Count(t => t.Status == TicketStatus.Waiting)),
            new("closed", "Erledigt", closed.Count),
            new("rejected", "Abgelehnt", visible.Count(t => t.Status == TicketStatus.Rejected))
        };

        var byType = new List<TicketCountBucket>
        {
            new("maintenance", "Instandhaltung (Hausmeister)", active.Count(t => t.Type == TicketType.Maintenance)),
            new("task", "Aufgabe", active.Count(t => t.Type == TicketType.Task)),
            new("bug", "Fehler", active.Count(t => t.Type == TicketType.Bug)),
            new("idea", "Idee", active.Count(t => t.Type == TicketType.Idea))
        };

        var byPriority = new List<TicketCountBucket>
        {
            new("high", "Hoch", active.Count(t => t.Priority == TicketPriority.High)),
            new("medium", "Mittel", active.Count(t => t.Priority == TicketPriority.Medium)),
            new("low", "Niedrig", active.Count(t => t.Priority == TicketPriority.Low))
        };

        return new TicketDashboardStats(
            TotalVisible: visible.Count,
            TotalActive: active.Count,
            OpenCount: visible.Count(t => t.Status == TicketStatus.Open),
            AcceptedCount: visible.Count(t => t.Status == TicketStatus.Accepted),
            InProgressCount: visible.Count(t => t.Status == TicketStatus.InProgress),
            WaitingCount: visible.Count(t => t.Status == TicketStatus.Waiting),
            ClosedCount: closed.Count,
            ClosedLast30Days: closedLast30,
            OverdueCount: overdue.Count,
            UnassignedActiveCount: unassigned.Count,
            AverageResolutionDays: avgDays,
            ByStatus: byStatus,
            ByType: byType,
            ByPriority: byPriority,
            OverdueTickets: overdue,
            UnassignedTickets: unassigned);
    }

    public async Task<MyDashboardTickets> GetMyDashboardTicketsAsync(
        string userId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var groupIds = await GetActiveGroupIdsAsync(db, userId, ct);

        var allActive = await db.SupportTickets
            .AsNoTracking()
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.AssignedToGroup)
            .Include(t => t.ChecklistItems)
            .Where(t => t.Status != TicketStatus.Closed && t.Status != TicketStatus.Rejected)
            .OrderByDescending(t => t.Priority)
            .ThenBy(t => t.DueDateUtc.HasValue ? 0 : 1)
            .ThenBy(t => t.DueDateUtc)
            .ThenByDescending(t => t.UpdatedAtUtc)
            .ToListAsync(ct);

        var assigned = allActive
            .Where(t => IsAssignedToUserOrGroup(t, userId, groupIds))
            .ToList();

        var created = allActive
            .Where(t => string.Equals(t.CreatedByUserId, userId, StringComparison.Ordinal))
            .ToList();

        _ = isAdmin;
        return new MyDashboardTickets(assigned, created);
    }

    public async Task<TicketAssignableTargets> GetAssignableTargetsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var users = await db.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.DisplayName)
            .Select(u => new TicketAssignableUser(u.Id, u.DisplayName, u.Email ?? ""))
            .ToListAsync(ct);

        var groups = await db.ParishGroups
            .AsNoTracking()
            .OrderBy(g => g.Name)
            .Select(g => new TicketAssignableGroup(g.Id, g.Name))
            .ToListAsync(ct);

        return new TicketAssignableTargets(users, groups);
    }

    public async Task<TicketSettings> GetSettingsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var settings = await db.TicketSettings
            .AsNoTracking()
            .Include(s => s.DefaultMaintenanceUser)
            .Include(s => s.DefaultMaintenanceGroup)
            .FirstOrDefaultAsync(s => s.Id == 1, ct);

        return settings ?? new TicketSettings { Id = 1 };
    }

    public async Task SaveSettingsAsync(
        string? defaultMaintenanceUserId,
        int? defaultMaintenanceGroupId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);

        var cleanUserId = string.IsNullOrWhiteSpace(defaultMaintenanceUserId) ? null : defaultMaintenanceUserId.Trim();
        int? cleanGroupId = cleanUserId is not null ? null : defaultMaintenanceGroupId;

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var settings = await db.TicketSettings.FirstOrDefaultAsync(s => s.Id == 1, ct);
        if (settings is null)
        {
            settings = new TicketSettings { Id = 1 };
            db.TicketSettings.Add(settings);
        }

        settings.DefaultMaintenanceUserId = cleanUserId;
        settings.DefaultMaintenanceGroupId = cleanGroupId;
        settings.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
    }

    public async Task<SupportTicket> CreateTicketAsync(
        TicketType type,
        string title,
        string description,
        string? affectedArea,
        string creatorUserId,
        CancellationToken ct = default,
        TicketPriority priority = TicketPriority.Medium,
        string? assignedToUserId = null,
        int? assignedToGroupId = null,
        DateTime? dueDateUtc = null,
        bool isPrivate = false,
        string? photoUrl = null)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Bitte einen kurzen, aussagekräftigen Titel angeben.");
        }
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Bitte eine Beschreibung angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var cleanAssignedUserId = string.IsNullOrWhiteSpace(assignedToUserId) ? null : assignedToUserId.Trim();
        int? cleanAssignedGroupId = cleanAssignedUserId is not null ? null : assignedToGroupId;

        // Auto-assign Maintenance (Hausmeister) tickets to configured default target if unassigned
        if (type == TicketType.Maintenance && cleanAssignedUserId is null && !cleanAssignedGroupId.HasValue)
        {
            var settings = await db.TicketSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, ct);
            if (settings is not null)
            {
                cleanAssignedUserId = settings.DefaultMaintenanceUserId;
                cleanAssignedGroupId = cleanAssignedUserId is null ? settings.DefaultMaintenanceGroupId : null;
            }
        }

        var now = DateTime.UtcNow;
        var ticket = new SupportTicket
        {
            Type = type,
            Priority = priority,
            Status = TicketStatus.Open,
            Title = title.Trim(),
            Description = description.Trim(),
            AffectedArea = string.IsNullOrWhiteSpace(affectedArea) ? null : affectedArea.Trim(),
            CreatedByUserId = creatorUserId,
            AssignedToUserId = cleanAssignedUserId,
            AssignedToGroupId = cleanAssignedGroupId,
            DueDateUtc = dueDateUtc,
            IsPrivate = isPrivate,
            PhotoUrl = string.IsNullOrWhiteSpace(photoUrl) ? null : photoUrl.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.SupportTickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");

        if (cleanAssignedUserId is not null || cleanAssignedGroupId.HasValue)
        {
            await SendAssignmentEmailsAsync(db, ticket, creatorUserId, isReassignment: false, ct);
        }

        return ticket;
    }

    public async Task UpdateTicketAsync(
        int ticketId,
        TicketType type,
        string title,
        string description,
        string? affectedArea,
        string actorUserId,
        bool isAdmin,
        CancellationToken ct = default,
        DateTime? dueDateUtc = null,
        bool? isPrivate = null,
        string? photoUrl = null)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Bitte einen Titel angeben.");
        }
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Bitte eine Beschreibung angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        if (!isAdmin && !string.Equals(ticket.CreatedByUserId, actorUserId, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Sie dürfen nur Ihre eigenen Tickets bearbeiten.");
        }

        ticket.Type = type;
        ticket.Title = title.Trim();
        ticket.Description = description.Trim();
        ticket.AffectedArea = string.IsNullOrWhiteSpace(affectedArea) ? null : affectedArea.Trim();
        if (dueDateUtc.HasValue || isPrivate.HasValue)
        {
            ticket.DueDateUtc = dueDateUtc;
        }
        if (isPrivate.HasValue)
        {
            ticket.IsPrivate = isPrivate.Value;
        }
        if (photoUrl is not null)
        {
            ticket.PhotoUrl = string.IsNullOrWhiteSpace(photoUrl) ? null : photoUrl.Trim();
        }
        ticket.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
    }

    public async Task UpdatePhotoUrlAsync(
        int ticketId,
        string? photoUrl,
        string actorUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        var actorGroupIds = await GetActiveGroupIdsAsync(db, actorUserId, ct);
        var canEdit = isAdmin
            || string.Equals(ticket.CreatedByUserId, actorUserId, StringComparison.Ordinal)
            || IsAssignedToUserOrGroup(ticket, actorUserId, actorGroupIds);

        if (!canEdit)
        {
            throw new UnauthorizedAccessException("Sie dürfen kein Foto zu diesem Ticket hinzufügen.");
        }

        ticket.PhotoUrl = string.IsNullOrWhiteSpace(photoUrl) ? null : photoUrl.Trim();
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
    }

    public async Task AssignTicketAsync(
        int ticketId,
        string? assignedToUserId,
        int? assignedToGroupId,
        string actorUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        var actorGroupIds = await GetActiveGroupIdsAsync(db, actorUserId, ct);
        var canAssign = isAdmin
            || string.Equals(ticket.CreatedByUserId, actorUserId, StringComparison.Ordinal)
            || IsAssignedToUserOrGroup(ticket, actorUserId, actorGroupIds)
            || (string.IsNullOrEmpty(ticket.AssignedToUserId) && !ticket.AssignedToGroupId.HasValue);

        if (!canAssign)
        {
            throw new UnauthorizedAccessException("Nur der Zugewiesene, der Ersteller oder ein Admin darf dieses Ticket umverteilen.");
        }

        var cleanUserId = string.IsNullOrWhiteSpace(assignedToUserId) ? null : assignedToUserId.Trim();
        int? cleanGroupId = cleanUserId is not null ? null : assignedToGroupId;

        var changed = !string.Equals(ticket.AssignedToUserId, cleanUserId, StringComparison.Ordinal)
            || ticket.AssignedToGroupId != cleanGroupId;

        ticket.AssignedToUserId = cleanUserId;
        ticket.AssignedToGroupId = cleanGroupId;
        ticket.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");

        if (changed && (cleanUserId is not null || cleanGroupId.HasValue))
        {
            await SendAssignmentEmailsAsync(db, ticket, actorUserId, isReassignment: true, ct);
        }
    }

    public async Task ClaimTicketAsync(int ticketId, string userId, bool isAdmin, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        var groupIds = await GetActiveGroupIdsAsync(db, userId, ct);
        if (!CanUserViewTicket(ticket, userId, isAdmin, groupIds))
        {
            throw new UnauthorizedAccessException("Kein Zugriff auf dieses Ticket.");
        }

        if (!string.IsNullOrEmpty(ticket.AssignedToUserId) && !isAdmin)
        {
            throw new InvalidOperationException("Dieses Ticket ist bereits einer Person zugewiesen.");
        }

        ticket.AssignedToUserId = userId;
        ticket.AssignedToGroupId = null;
        if (ticket.Status == TicketStatus.Open || ticket.Status == TicketStatus.Accepted)
        {
            ticket.Status = TicketStatus.InProgress;
            ticket.StatusUpdatedByUserId = userId;
        }
        ticket.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
    }

    public async Task SetPriorityAsync(int ticketId, TicketPriority priority, bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        ticket.Priority = priority;
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
    }

    public async Task SetStatusAsync(int ticketId, TicketStatus status, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        if (!isAdmin)
        {
            // Accepted / Rejected remain Admin-only triage decisions
            if (status == TicketStatus.Accepted || status == TicketStatus.Rejected)
            {
                throw new UnauthorizedAccessException("Diese Aktion ist nur für Admins erlaubt.");
            }

            var actorGroupIds = await GetActiveGroupIdsAsync(db, actorUserId, ct);
            var isAssignee = IsAssignedToUserOrGroup(ticket, actorUserId, actorGroupIds);
            var isCreator = string.Equals(ticket.CreatedByUserId, actorUserId, StringComparison.Ordinal);

            if (!isAssignee && !(isCreator && (status == TicketStatus.Closed || status == TicketStatus.Open)))
            {
                throw new UnauthorizedAccessException("Nur der Zugewiesene oder ein Admin darf diesen Status setzen.");
            }
        }

        var oldStatus = ticket.Status;
        ticket.Status = status;
        ticket.StatusUpdatedByUserId = actorUserId;
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        ticket.ClosedAtUtc = status == TicketStatus.Closed ? DateTime.UtcNow : null;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");

        if (oldStatus != status && (status == TicketStatus.Closed || status == TicketStatus.Waiting))
        {
            await SendStatusOrCommentEmailsAsync(
                db,
                ticket,
                actorUserId,
                subjectPrefix: $"Status geändert ({GetStatusLabel(status)})",
                messageHtml: $"<p>Der Status des Tickets <strong>#{ticket.Id} – {WebUtility.HtmlEncode(ticket.Title)}</strong> wurde auf <strong>{WebUtility.HtmlEncode(GetStatusLabel(status))}</strong> gesetzt.</p>",
                ct);
        }
    }

    public async Task UpdateAdminNotesAsync(int ticketId, string? adminNotes, bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        ticket.AdminNotes = string.IsNullOrWhiteSpace(adminNotes) ? null : adminNotes.Trim();
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
    }

    public async Task<TicketComment> AddCommentAsync(
        int ticketId,
        string content,
        string authorUserId,
        bool isAdmin,
        int? parentCommentId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new ArgumentException("Bitte einen Kommentartext eingeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        var authorGroupIds = await GetActiveGroupIdsAsync(db, authorUserId, ct);
        if (!CanUserViewTicket(ticket, authorUserId, isAdmin, authorGroupIds))
        {
            throw new UnauthorizedAccessException("Kein Zugriff auf dieses Ticket.");
        }

        if (parentCommentId.HasValue)
        {
            var parentExists = await db.TicketComments.AnyAsync(c => c.Id == parentCommentId.Value && c.TicketId == ticketId, ct);
            if (!parentExists)
            {
                parentCommentId = null;
            }
        }

        var comment = new TicketComment
        {
            TicketId = ticketId,
            ParentCommentId = parentCommentId,
            AuthorUserId = authorUserId,
            Content = content.Trim(),
            IsAdminAuthor = isAdmin,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.TicketComments.Add(comment);
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");

        var authorName = await db.Users.AsNoTracking()
            .Where(u => u.Id == authorUserId)
            .Select(u => u.DisplayName)
            .FirstOrDefaultAsync(ct) ?? "Ein Mitglied";

        await SendStatusOrCommentEmailsAsync(
            db,
            ticket,
            authorUserId,
            subjectPrefix: "Neuer Kommentar",
            messageHtml: $"<p><strong>{WebUtility.HtmlEncode(authorName)}</strong> hat Ticket <strong>#{ticket.Id} – {WebUtility.HtmlEncode(ticket.Title)}</strong> kommentiert:</p><blockquote style='border-left:3px solid #1F5C4B; padding-left:10px; color:#333;'>{WebUtility.HtmlEncode(comment.Content)}</blockquote>",
            ct);

        return comment;
    }

    public async Task<TicketChecklistItem> AddChecklistItemAsync(
        int ticketId,
        string title,
        string actorUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Bitte einen Text für die Teilaufgabe eingeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        var actorGroupIds = await GetActiveGroupIdsAsync(db, actorUserId, ct);
        if (!CanModifyChecklist(ticket, actorUserId, isAdmin, actorGroupIds))
        {
            throw new UnauthorizedAccessException("Nur Ersteller, Zugewiesene oder Admins dürfen die Checkliste bearbeiten.");
        }

        var maxOrder = await db.TicketChecklistItems
            .Where(i => i.TicketId == ticketId)
            .Select(i => (int?)i.SortOrder)
            .MaxAsync(ct) ?? -1;

        var item = new TicketChecklistItem
        {
            TicketId = ticketId,
            Title = title.Trim(),
            IsDone = false,
            SortOrder = maxOrder + 1
        };

        db.TicketChecklistItems.Add(item);
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
        return item;
    }

    public async Task ToggleChecklistItemAsync(
        int itemId,
        string actorUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.TicketChecklistItems
            .Include(i => i.Ticket)
            .FirstOrDefaultAsync(i => i.Id == itemId, ct)
            ?? throw new InvalidOperationException("Checklisten-Eintrag nicht gefunden.");

        var actorGroupIds = await GetActiveGroupIdsAsync(db, actorUserId, ct);
        if (!CanModifyChecklist(item.Ticket, actorUserId, isAdmin, actorGroupIds))
        {
            throw new UnauthorizedAccessException("Nur Ersteller, Zugewiesene oder Admins dürfen die Checkliste bearbeiten.");
        }

        item.IsDone = !item.IsDone;
        item.CompletedByUserId = item.IsDone ? actorUserId : null;
        item.CompletedAtUtc = item.IsDone ? DateTime.UtcNow : null;
        item.Ticket.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
    }

    public async Task DeleteChecklistItemAsync(
        int itemId,
        string actorUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.TicketChecklistItems
            .Include(i => i.Ticket)
            .FirstOrDefaultAsync(i => i.Id == itemId, ct)
            ?? throw new InvalidOperationException("Checklisten-Eintrag nicht gefunden.");

        var actorGroupIds = await GetActiveGroupIdsAsync(db, actorUserId, ct);
        if (!CanModifyChecklist(item.Ticket, actorUserId, isAdmin, actorGroupIds))
        {
            throw new UnauthorizedAccessException("Nur Ersteller, Zugewiesene oder Admins dürfen die Checkliste bearbeiten.");
        }

        item.Ticket.UpdatedAtUtc = DateTime.UtcNow;
        db.TicketChecklistItems.Remove(item);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
    }

    public async Task<string> GenerateAntigravityPromptAsync(int ticketId, bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        var ticket = await GetTicketDetailsAsync(ticketId, ct: ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        return GenerateAntigravityPrompt(ticket);
    }

    public static string GenerateAntigravityPrompt(SupportTicket ticket)
    {
        var sb = new StringBuilder();
        var isBug = ticket.Type == TicketType.Bug;

        sb.AppendLine(ticket.Type switch
        {
            TicketType.Bug => $"# Aufgabe: Fehlerbehebung aus internem Ticket #{ticket.Id}",
            TicketType.Idea => $"# Aufgabe: Umsetzung einer Verbesserungsidee aus internem Ticket #{ticket.Id}",
            _ => $"# Aufgabe: Umsetzung aus internem Ticket #{ticket.Id} ({GetTypeLabel(ticket.Type)})"
        });
        sb.AppendLine();
        sb.AppendLine("## Ticket-Übersicht");
        var promptTypeLabel = ticket.Type == TicketType.Idea
            ? "Idee zur Verbesserung (Feature/Enhancement)"
            : GetTypeLabel(ticket.Type);
        sb.AppendLine($"- **Typ:** {promptTypeLabel}");
        sb.AppendLine($"- **Priorität:** {GetPriorityLabel(ticket.Priority)}");
        sb.AppendLine($"- **Status:** {GetStatusLabel(ticket.Status)}");
        sb.AppendLine($"- **Titel:** {ticket.Title}");
        if (!string.IsNullOrWhiteSpace(ticket.AffectedArea))
        {
            sb.AppendLine($"- **Betroffener Bereich / Ort:** {ticket.AffectedArea}");
        }
        if (ticket.DueDateUtc.HasValue)
        {
            sb.AppendLine($"- **Fällig bis:** {ticket.DueDateUtc.Value.ToLocalTime():dd.MM.yyyy}");
        }
        if (ticket.CreatedByUser is not null)
        {
            sb.AppendLine($"- **Gemeldet von:** {ticket.CreatedByUser.DisplayName} am {ticket.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}");
        }
        sb.AppendLine();

        sb.AppendLine("## Beschreibung");
        sb.AppendLine(ticket.Description.Trim());
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(ticket.AdminNotes))
        {
            sb.AppendLine("## Ergänzungen & Vorgaben des Admins");
            sb.AppendLine(ticket.AdminNotes.Trim());
            sb.AppendLine();
        }

        var comments = ticket.Comments.OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id).ToList();
        if (comments.Count > 0)
        {
            sb.AppendLine("## Diskussion & Rückfragen (Kommentare)");
            foreach (var c in comments)
            {
                var roleTag = c.IsAdminAuthor ? "Admin" : "Nutzer";
                var author = c.AuthorUser?.DisplayName ?? "Unbekannt";
                var replyInfo = c.ParentComment is not null
                    ? $" (Antwort auf {c.ParentComment.AuthorUser?.DisplayName ?? "Kommentar"})"
                    : "";
                sb.AppendLine($"- **{author} [{roleTag}]{replyInfo}** ({c.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}):");
                sb.AppendLine($"  {c.Content.Replace("\r\n", "\n").Replace("\n", "\n  ")}");
            }
            sb.AppendLine();
        }

        sb.AppendLine("## Anweisung für Antigravity");
        if (isBug)
        {
            sb.AppendLine("1. Analysiere die Ursache dieses Fehlers im Projekt `GemeindeApp` (ASP.NET Core Blazor Server + EF Core SQLite).");
            sb.AppendLine("2. Behebe den Fehler sauber und vollständig, ohne bestehende Funktionen zu beeinträchtigen.");
            sb.AppendLine("3. Ergänze nach Möglichkeit einen Regressionstest in `GemeindeApp.Tests` und verifiziere Build & Unit-Tests.");
        }
        else
        {
            sb.AppendLine("1. Prüfe den bestehenden Code im Projekt `GemeindeApp` (ASP.NET Core Blazor Server + EF Core SQLite) und setze die beschriebene Aufgabe/Idee passend zur bestehenden Architektur und zum Design um.");
            sb.AppendLine("2. Achte bei Datenbankänderungen auf idempotente SQLite-Schema-Upgrades für bestehende Datenbanken.");
            sb.AppendLine("3. Ergänze passende Unit-Tests in `GemeindeApp.Tests` und verifiziere Build & Unit-Tests.");
        }

        return sb.ToString().TrimEnd();
    }

    public static string GetTypeLabel(TicketType type) => type switch
    {
        TicketType.Bug => "Fehler",
        TicketType.Idea => "Idee",
        TicketType.Maintenance => "Instandhaltung (Hausmeister)",
        TicketType.Task => "Aufgabe",
        _ => type.ToString()
    };

    public static string GetTypeIcon(TicketType type) => type switch
    {
        TicketType.Bug => "🐛",
        TicketType.Idea => "💡",
        TicketType.Maintenance => "🔧",
        TicketType.Task => "✅",
        _ => "🎫"
    };

    public static string GetPriorityLabel(TicketPriority priority) => priority switch
    {
        TicketPriority.High => "Hoch",
        TicketPriority.Medium => "Mittel",
        TicketPriority.Low => "Niedrig",
        _ => priority.ToString()
    };

    public static string GetStatusLabel(TicketStatus status) => status switch
    {
        TicketStatus.Open => "Neu / Offen",
        TicketStatus.Accepted => "Angenommen",
        TicketStatus.InProgress => "In Bearbeitung",
        TicketStatus.Waiting => "Rückfrage / Wartend",
        TicketStatus.Rejected => "Abgelehnt",
        TicketStatus.Closed => "Erledigt",
        _ => status.ToString()
    };

    public static bool IsFinished(TicketStatus status)
        => status == TicketStatus.Closed || status == TicketStatus.Rejected;

    public static bool IsOverdue(SupportTicket ticket, DateTime? nowUtc = null)
        => !IsFinished(ticket.Status)
            && ticket.DueDateUtc.HasValue
            && ticket.DueDateUtc.Value.Date < (nowUtc ?? DateTime.UtcNow).Date;

    private async Task SendAssignmentEmailsAsync(
        ApplicationDbContext db,
        SupportTicket ticket,
        string actorUserId,
        bool isReassignment,
        CancellationToken ct)
    {
        if (_emailService is null) return;

        var recipients = new List<ApplicationUser>();
        if (!string.IsNullOrEmpty(ticket.AssignedToUserId))
        {
            var u = await db.Users.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == ticket.AssignedToUserId && x.IsActive, ct);
            if (u is not null && !string.Equals(u.Id, actorUserId, StringComparison.Ordinal))
            {
                recipients.Add(u);
            }
        }
        else if (ticket.AssignedToGroupId.HasValue)
        {
            var groupUsers = await db.GroupMemberships
                .AsNoTracking()
                .Where(m => m.GroupId == ticket.AssignedToGroupId.Value && m.Status == MembershipStatus.Active)
                .Select(m => m.User)
                .Where(u => u.IsActive && u.Id != actorUserId)
                .ToListAsync(ct);
            recipients.AddRange(groupUsers);
        }

        if (recipients.Count == 0) return;

        var actorName = await db.Users.AsNoTracking()
            .Where(u => u.Id == actorUserId)
            .Select(u => u.DisplayName)
            .FirstOrDefaultAsync(ct) ?? "Ein Gemeindemitglied";

        var dueInfo = ticket.DueDateUtc.HasValue
            ? $"<p><strong>Fällig bis:</strong> {ticket.DueDateUtc.Value.ToLocalTime():dd.MM.yyyy}</p>"
            : "";

        var actionText = isReassignment ? "dir neu zugewiesen" : "dir zugewiesen";
        var subject = $"[GemeindePortal] Ticket #{ticket.Id} zugewiesen: {ticket.Title}";
        var body = $"""
            <p>Hallo,</p>
            <p><strong>{WebUtility.HtmlEncode(actorName)}</strong> hat folgendes Ticket {actionText}:</p>
            <p>
                <strong>#{ticket.Id} – {WebUtility.HtmlEncode(ticket.Title)}</strong><br/>
                Kategorie: {WebUtility.HtmlEncode(GetTypeLabel(ticket.Type))} · Priorität: {WebUtility.HtmlEncode(GetPriorityLabel(ticket.Priority))}
            </p>
            {dueInfo}
            <p>{WebUtility.HtmlEncode(ticket.Description)}</p>
            """;

        foreach (var recipient in recipients.Where(r => !string.IsNullOrWhiteSpace(r.Email)).DistinctBy(r => r.Id))
        {
            await _emailService.SendEmailAsync(
                recipient.Email!,
                subject,
                body,
                actionUrl: $"/tickets/{ticket.Id}",
                actionLabel: "Ticket im Portal öffnen",
                ct: ct);
        }
    }

    private async Task SendStatusOrCommentEmailsAsync(
        ApplicationDbContext db,
        SupportTicket ticket,
        string actorUserId,
        string subjectPrefix,
        string messageHtml,
        CancellationToken ct)
    {
        if (_emailService is null) return;

        var recipientIds = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(ticket.CreatedByUserId))
        {
            recipientIds.Add(ticket.CreatedByUserId);
        }
        if (!string.IsNullOrEmpty(ticket.AssignedToUserId))
        {
            recipientIds.Add(ticket.AssignedToUserId);
        }
        if (ticket.AssignedToGroupId.HasValue)
        {
            var memberIds = await db.GroupMemberships
                .AsNoTracking()
                .Where(m => m.GroupId == ticket.AssignedToGroupId.Value && m.Status == MembershipStatus.Active)
                .Select(m => m.UserId)
                .ToListAsync(ct);
            foreach (var mid in memberIds) recipientIds.Add(mid);
        }

        recipientIds.Remove(actorUserId);
        if (recipientIds.Count == 0) return;

        var recipients = await db.Users
            .AsNoTracking()
            .Where(u => recipientIds.Contains(u.Id) && u.IsActive && u.ReceiveTicketCommentEmails && u.Email != null)
            .ToListAsync(ct);

        var subject = $"[GemeindePortal] {subjectPrefix}: #{ticket.Id} {ticket.Title}";
        foreach (var recipient in recipients)
        {
            await _emailService.SendEmailAsync(
                recipient.Email!,
                subject,
                messageHtml,
                actionUrl: $"/tickets/{ticket.Id}",
                actionLabel: "Ticket im Portal ansehen",
                ct: ct);
        }
    }

    private static async Task<HashSet<int>> GetActiveGroupIdsAsync(
        ApplicationDbContext db,
        string? userId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return [];
        }

        var ids = await db.GroupMemberships
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.Status == MembershipStatus.Active)
            .Select(m => m.GroupId)
            .ToListAsync(ct);

        return ids.ToHashSet();
    }

    private static bool CanUserViewTicket(
        SupportTicket ticket,
        string userId,
        bool isAdmin,
        HashSet<int> userGroupIds)
    {
        if (!ticket.IsPrivate || isAdmin)
        {
            return true;
        }

        return string.Equals(ticket.CreatedByUserId, userId, StringComparison.Ordinal)
            || IsAssignedToUserOrGroup(ticket, userId, userGroupIds);
    }

    private static bool IsAssignedToUserOrGroup(
        SupportTicket ticket,
        string userId,
        HashSet<int> userGroupIds)
    {
        if (!string.IsNullOrEmpty(ticket.AssignedToUserId)
            && string.Equals(ticket.AssignedToUserId, userId, StringComparison.Ordinal))
        {
            return true;
        }

        return ticket.AssignedToGroupId.HasValue && userGroupIds.Contains(ticket.AssignedToGroupId.Value);
    }

    private static bool CanModifyChecklist(
        SupportTicket ticket,
        string userId,
        bool isAdmin,
        HashSet<int> userGroupIds)
    {
        return isAdmin
            || string.Equals(ticket.CreatedByUserId, userId, StringComparison.Ordinal)
            || IsAssignedToUserOrGroup(ticket, userId, userGroupIds);
    }

    private static void EnsureAdmin(bool isAdmin)
    {
        if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Diese Aktion ist nur für Admins erlaubt.");
        }
    }
}
