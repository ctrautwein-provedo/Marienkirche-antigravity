using Microsoft.AspNetCore.Identity;

namespace GemeindeApp.Core.Entities;

public class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public bool PhoneVisibleToMembers { get; set; }
    public bool ReceiveTicketCommentEmails { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
}
