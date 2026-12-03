using System.Text;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed class TicketService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly ParishLiveNotifier _notifier;

    public TicketService(IDbContextFactory<ApplicationDbContext> dbFactory, ParishLiveNotifier notifier)
    {
        _dbFactory = dbFactory;
        _notifier = notifier;
    }

    public async Task<IReadOnlyList<SupportTicket>> GetTicketsAsync(
        string? onlyCreatedByUserId = null,
        TicketType? type = null,
        TicketStatus? status = null,
        TicketPriority? priority = null,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.SupportTickets
            .AsNoTracking()
            .Include(t => t.CreatedByUser)
            .Include(t => t.Comments)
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

        return await query
            .OrderBy(t => t.Status == TicketStatus.Closed || t.Status == TicketStatus.Rejected ? 1 : 0)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.UpdatedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<SupportTicket?> GetTicketDetailsAsync(int ticketId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.SupportTickets
            .AsNoTracking()
            .Include(t => t.CreatedByUser)
            .Include(t => t.StatusUpdatedByUser)
            .Include(t => t.Comments.OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id))
                .ThenInclude(c => c.AuthorUser)
            .Include(t => t.Comments)
                .ThenInclude(c => c.ParentComment)
                    .ThenInclude(p => p!.AuthorUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);
    }

    public async Task<SupportTicket> CreateTicketAsync(
        TicketType type,
        string title,
        string description,
        string? affectedArea,
        string creatorUserId,
        CancellationToken ct = default)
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
        var now = DateTime.UtcNow;
        var ticket = new SupportTicket
        {
            Type = type,
            Priority = TicketPriority.Medium,
            Status = TicketStatus.Open,
            Title = title.Trim(),
            Description = description.Trim(),
            AffectedArea = string.IsNullOrWhiteSpace(affectedArea) ? null : affectedArea.Trim(),
            CreatedByUserId = creatorUserId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.SupportTickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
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
        CancellationToken ct = default)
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
        EnsureAdmin(isAdmin);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        ticket.Status = status;
        ticket.StatusUpdatedByUserId = actorUserId;
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        ticket.ClosedAtUtc = status == TicketStatus.Closed ? DateTime.UtcNow : null;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("tickets");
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
        return comment;
    }

    public async Task<string> GenerateAntigravityPromptAsync(int ticketId, bool isAdmin, CancellationToken ct = default)
    {
        EnsureAdmin(isAdmin);
        var ticket = await GetTicketDetailsAsync(ticketId, ct)
            ?? throw new InvalidOperationException("Ticket nicht gefunden.");

        return GenerateAntigravityPrompt(ticket);
    }

    public static string GenerateAntigravityPrompt(SupportTicket ticket)
    {
        var sb = new StringBuilder();
        var isBug = ticket.Type == TicketType.Bug;

        sb.AppendLine(isBug
            ? $"# Aufgabe: Fehlerbehebung aus internem Ticket #{ticket.Id}"
            : $"# Aufgabe: Umsetzung einer Verbesserungsidee aus internem Ticket #{ticket.Id}");
        sb.AppendLine();
        sb.AppendLine("## Ticket-Übersicht");
        sb.AppendLine($"- **Typ:** {(isBug ? "Fehler (Bug)" : "Idee zur Verbesserung (Feature/Enhancement)")}");
        sb.AppendLine($"- **Priorität:** {GetPriorityLabel(ticket.Priority)}");
        sb.AppendLine($"- **Status:** {GetStatusLabel(ticket.Status)}");
        sb.AppendLine($"- **Titel:** {ticket.Title}");
        if (!string.IsNullOrWhiteSpace(ticket.AffectedArea))
        {
            sb.AppendLine($"- **Betroffener Bereich / Seite:** {ticket.AffectedArea}");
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
            sb.AppendLine("1. Prüfe den bestehenden Code im Projekt `GemeindeApp` (ASP.NET Core Blazor Server + EF Core SQLite) und setze die beschriebene Idee passend zur bestehenden Architektur und zum Design um.");
            sb.AppendLine("2. Achte bei Datenbankänderungen auf idempotente SQLite-Schema-Upgrades für bestehende Datenbanken.");
            sb.AppendLine("3. Ergänze passende Unit-Tests in `GemeindeApp.Tests` und verifiziere Build & Unit-Tests.");
        }

        return sb.ToString().TrimEnd();
    }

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
        TicketStatus.Rejected => "Abgelehnt",
        TicketStatus.Closed => "Geschlossen",
        _ => status.ToString()
    };

    private static void EnsureAdmin(bool isAdmin)
    {
        if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Diese Aktion ist nur für Admins erlaubt.");
        }
    }
}
