namespace GemeindeApp.Core.Entities;

public enum OnboardingStatus
{
    NotStarted = 0,
    InProgress = 1,
    Paused = 2,
    Completed = 3,
    Dismissed = 4
}

public class UserOnboardingState
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    public OnboardingStatus Status { get; set; } = OnboardingStatus.NotStarted;
    public string? CurrentTopicKey { get; set; }
    public int CurrentStepIndex { get; set; }
    public string CompletedTopicKeysCsv { get; set; } = string.Empty;
    public bool HideResumeBanner { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
