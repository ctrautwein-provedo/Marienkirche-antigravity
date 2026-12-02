namespace GemeindeApp.Core.Entities;

public class ChatChannel
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Topic { get; set; }
    public int? GroupId { get; set; }
    public ParishGroup? Group { get; set; }
    public bool IsDirectMessage { get; set; }
    public string? ParticipantOneId { get; set; }
    public string? ParticipantTwoId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
    public ICollection<ChatReadReceipt> ReadReceipts { get; set; } = new List<ChatReadReceipt>();
}

public class ChatMessage
{
    public int Id { get; set; }
    public int ChannelId { get; set; }
    public ChatChannel Channel { get; set; } = null!;
    public string SenderUserId { get; set; } = string.Empty;
    public ApplicationUser SenderUser { get; set; } = null!;
    public string Content { get; set; } = string.Empty;
    public int? ReplyToMessageId { get; set; }
    public ChatMessage? ReplyToMessage { get; set; }
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}

public class ChatReadReceipt
{
    public int Id { get; set; }
    public int ChannelId { get; set; }
    public ChatChannel Channel { get; set; } = null!;
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public DateTime LastReadAt { get; set; } = DateTime.UtcNow;
}
