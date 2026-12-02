namespace GemeindeApp.Core.Entities;

public enum CouncilTaskType
{
    Protokollant = 0,
    Andacht = 1
}

public enum CouncilProtocolStatus
{
    None = 0,
    Draft = 1,
    Approved = 2
}

public class CouncilMeeting
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime StartLocal { get; set; }
    public DateTime EndLocal { get; set; }
    public string Location { get; set; } = "Pfarrhaus, Dorstigstraße 5";
    public string? AgendaMarkdown { get; set; }
    public string? Notes { get; set; }

    public string? MinuteTakerUserId { get; set; }
    public ApplicationUser? MinuteTakerUser { get; set; }

    public string? DevotionUserId { get; set; }
    public ApplicationUser? DevotionUser { get; set; }
    public string? DevotionTopic { get; set; }

    public CouncilProtocolStatus ProtocolStatus { get; set; } = CouncilProtocolStatus.None;

    public string? DraftProtocolMarkdown { get; set; }
    public string? DraftProtocolFileName { get; set; }
    public string? DraftProtocolOriginalFileName { get; set; }
    public DateTime? DraftUpdatedAtUtc { get; set; }
    public string? DraftUpdatedByUserId { get; set; }
    public ApplicationUser? DraftUpdatedByUser { get; set; }

    public string? ApprovedProtocolMarkdown { get; set; }
    public string? ApprovedProtocolFileName { get; set; }
    public string? ApprovedProtocolOriginalFileName { get; set; }
    public DateOnly? ProtocolApprovedOn { get; set; }
    public string? ApprovalNumber { get; set; }
    public string? ApprovedInMeetingNote { get; set; }
    public string? ProtocolApprovedByUserId { get; set; }
    public ApplicationUser? ProtocolApprovedByUser { get; set; }
    public DateTime? ProtocolApprovedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }

    public ICollection<CouncilProtocolRevision> ProtocolRevisions { get; set; } = new List<CouncilProtocolRevision>();
}

public class CouncilProtocolRevision
{
    public int Id { get; set; }
    public int CouncilMeetingId { get; set; }
    public CouncilMeeting CouncilMeeting { get; set; } = null!;
    public string MarkdownContent { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public bool IsApprovalSnapshot { get; set; }
    public DateTime EditedAtUtc { get; set; } = DateTime.UtcNow;
    public string? EditedByUserId { get; set; }
    public ApplicationUser? EditedByUser { get; set; }
}
