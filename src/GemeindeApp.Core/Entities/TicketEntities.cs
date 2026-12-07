namespace GemeindeApp.Core.Entities;

public enum TicketType
{
    Bug = 0,
    Idea = 1,
    Maintenance = 2,
    Task = 3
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
    Closed = 3,
    InProgress = 4,
    Waiting = 5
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
    public string? AssignedToUserId { get; set; }
    public ApplicationUser? AssignedToUser { get; set; }
    public int? AssignedToGroupId { get; set; }
    public ParishGroup? AssignedToGroup { get; set; }
    public DateTime? DueDateUtc { get; set; }
    public bool IsPrivate { get; set; }
    public string? PhotoUrl { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? StatusUpdatedByUserId { get; set; }
    public ApplicationUser? StatusUpdatedByUser { get; set; }
    public DateTime? ClosedAtUtc { get; set; }

    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
    public ICollection<TicketChecklistItem> ChecklistItems { get; set; } = new List<TicketChecklistItem>();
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

public class TicketChecklistItem
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public SupportTicket Ticket { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public bool IsDone { get; set; }
    public int SortOrder { get; set; }
    public string? CompletedByUserId { get; set; }
    public ApplicationUser? CompletedByUser { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

public class TicketSettings
{
    public int Id { get; set; } = 1;
    public string? DefaultMaintenanceUserId { get; set; }
    public ApplicationUser? DefaultMaintenanceUser { get; set; }
    public int? DefaultMaintenanceGroupId { get; set; }
    public ParishGroup? DefaultMaintenanceGroup { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
