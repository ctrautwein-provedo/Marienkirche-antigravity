namespace GemeindeApp.Core.Entities;

public enum GroupCategory
{
    Musik = 0,
    Ausschuss = 1,
    Jugend = 2,
    Gemeindeleben = 3,
    Seelsorge = 4
}

public enum GroupMemberRole
{
    Member = 0,
    Leader = 1
}

public enum MembershipStatus
{
    Active = 0,
    Pending = 1
}

public enum GroupJoinMode
{
    Open = 0,
    RequestToJoin = 1,
    InviteOnly = 2
}

public class ParishGroup
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public GroupCategory Category { get; set; } = GroupCategory.Gemeindeleben;
    public bool IsOpen { get; set; } = true;
    public GroupJoinMode JoinMode { get; set; } = GroupJoinMode.Open;
    public string? RegularScheduleText { get; set; }
    public string? MeetingPlace { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<GroupMembership> Memberships { get; set; } = new List<GroupMembership>();
    public ICollection<CalendarEvent> Events { get; set; } = new List<CalendarEvent>();
    public ICollection<WikiPage> WikiPages { get; set; } = new List<WikiPage>();
    public ICollection<ChatChannel> ChatChannels { get; set; } = new List<ChatChannel>();
}

public class GroupMembership
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public ParishGroup Group { get; set; } = null!;
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public GroupMemberRole Role { get; set; } = GroupMemberRole.Member;
    public MembershipStatus Status { get; set; } = MembershipStatus.Active;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
}
