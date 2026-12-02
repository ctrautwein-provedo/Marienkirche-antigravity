namespace GemeindeApp.Core.Entities;

public class OutboxEmail
{
    public int Id { get; set; }
    public string ToEmail { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public string? ActionLabel { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool DeliveredViaSmtp { get; set; }
}
