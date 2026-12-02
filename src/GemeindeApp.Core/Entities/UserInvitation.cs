using GemeindeApp.Core.Authorization;

namespace GemeindeApp.Core.Entities;

public class UserInvitation
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string AssignedRole { get; set; } = AppRoles.Benutzer;
    public int? TargetGroupId { get; set; }
    public ParishGroup? TargetGroup { get; set; }
    public string? InvitedByUserId { get; set; }
    public ApplicationUser? InvitedByUser { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(14);
    public DateTime? AcceptedAt { get; set; }
}
