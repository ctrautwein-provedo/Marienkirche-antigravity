namespace GemeindeApp.Core.Entities;

public enum TicketType
{
    Bug = 0,
    Idea = 1
}

public enum TicketPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum TicketStatus
{
    Open = 0,
    Accepted = 1,
    Rejected = 2,
    Closed = 3
}

public class SupportTicket
{
    public int Id { get; set; }
    public TicketType Type { get; set; } = TicketType.Bug;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? AdminNotes { get; set; }
    public string? AffectedArea { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public ApplicationUser CreatedByUser { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? StatusUpdatedByUserId { get; set; }
    public ApplicationUser? StatusUpdatedByUser { get; set; }
    public DateTime? ClosedAtUtc { get; set; }

    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
}

public class TicketComment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public SupportTicket Ticket { get; set; } = null!;
    public int? ParentCommentId { get; set; }
    public TicketComment? ParentComment { get; set; }
    public string AuthorUserId { get; set; } = string.Empty;
    public ApplicationUser AuthorUser { get; set; } = null!;
    public string Content { get; set; } = string.Empty;
    public bool IsAdminAuthor { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
