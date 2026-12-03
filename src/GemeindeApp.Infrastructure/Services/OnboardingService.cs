using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed record OnboardingPosition(
    OnboardingTopic Topic,
    int StepIndex,
    int TopicNumber,
    int TotalTopics);

public sealed record OnboardingTopicProgress(
    OnboardingTopic Topic,
    bool IsCompleted,
    bool IsPausedHere,
    bool IsNew);

public sealed record OnboardingOverview(
    OnboardingStatus Status,
    IReadOnlyList<OnboardingTopicProgress> Topics,
    int CompletedCount,
    int TotalCount,
    OnboardingPosition? ResumePosition,
    bool HideResumeBanner)
{
    public bool ShouldShowWelcome => Status == OnboardingStatus.NotStarted && TotalCount > 0;

    public bool ShouldShowResumeBanner =>
        (Status == OnboardingStatus.Paused || Status == OnboardingStatus.InProgress)
        && !HideResumeBanner
        && ResumePosition is not null;

    public bool HasUncompletedTopics => CompletedCount < TotalCount;
}

public sealed class OnboardingService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;

    public OnboardingService(IDbContextFactory<ApplicationDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<OnboardingOverview> GetOverviewAsync(
        string userId,
        OnboardingCapabilities capabilities,
        CancellationToken ct = default)
    {
        var available = OnboardingCatalog.GetTopicsFor(capabilities);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var state = await db.UserOnboardingStates
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId, ct);

        return BuildOverview(state, available);
    }

    public async Task<OnboardingPosition?> StartFullTourAsync(
        string userId,
        OnboardingCapabilities capabilities,
        bool restart = false,
        CancellationToken ct = default)
    {
        var available = OnboardingCatalog.GetTopicsFor(capabilities);
        if (available.Count == 0)
        {
            return null;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await GetOrCreateTrackedStateAsync(db, userId, ct);

        if (restart)
        {
            state.CompletedTopicKeysCsv = string.Empty;
        }

        var completed = ParseCompletedKeys(state.CompletedTopicKeysCsv);
        var firstTopic = restart
            ? available[0]
            : available.FirstOrDefault(t => !completed.Contains(t.Key)) ?? available[0];

        state.Status = OnboardingStatus.InProgress;
        state.CurrentTopicKey = firstTopic.Key;
        state.CurrentStepIndex = 0;
        state.HideResumeBanner = false;
        state.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return CreatePosition(available, firstTopic, 0);
    }

    public async Task<OnboardingPosition?> ResumeAsync(
        string userId,
        OnboardingCapabilities capabilities,
        CancellationToken ct = default)
    {
        var available = OnboardingCatalog.GetTopicsFor(capabilities);
        if (available.Count == 0)
        {
            return null;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await GetOrCreateTrackedStateAsync(db, userId, ct);

        var position = ResolveSafeResumePosition(state, available);
        if (position is null)
        {
            position = CreatePosition(available, available[0], 0);
        }

        state.Status = OnboardingStatus.InProgress;
        state.CurrentTopicKey = position.Topic.Key;
        state.CurrentStepIndex = position.StepIndex;
        state.HideResumeBanner = false;
        state.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return position;
    }

    public async Task SaveStepAsync(
        string userId,
        string topicKey,
        int stepIndex,
        string? markCompletedTopicKey = null,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await GetOrCreateTrackedStateAsync(db, userId, ct);

        if (!string.IsNullOrWhiteSpace(markCompletedTopicKey))
        {
            var completed = ParseCompletedKeys(state.CompletedTopicKeysCsv);
            completed.Add(markCompletedTopicKey);
            state.CompletedTopicKeysCsv = SerializeCompletedKeys(completed);
        }

        state.Status = OnboardingStatus.InProgress;
        state.CurrentTopicKey = topicKey;
        state.CurrentStepIndex = Math.Max(0, stepIndex);
        state.HideResumeBanner = false;
        state.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
    }

    public async Task PauseAsync(
        string userId,
        string topicKey,
        int stepIndex,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await GetOrCreateTrackedStateAsync(db, userId, ct);

        state.Status = OnboardingStatus.Paused;
        state.CurrentTopicKey = topicKey;
        state.CurrentStepIndex = Math.Max(0, stepIndex);
        state.HideResumeBanner = false;
        state.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
    }

    public async Task CompleteTopicAsync(
        string userId,
        string topicKey,
        OnboardingCapabilities capabilities,
        bool isFullTourFinalStep = false,
        CancellationToken ct = default)
    {
        var available = OnboardingCatalog.GetTopicsFor(capabilities);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await GetOrCreateTrackedStateAsync(db, userId, ct);

        var completed = ParseCompletedKeys(state.CompletedTopicKeysCsv);
        completed.Add(topicKey);
        state.CompletedTopicKeysCsv = SerializeCompletedKeys(completed);

        var allDone = available.Count > 0 && available.All(t => completed.Contains(t.Key));
        if (allDone || isFullTourFinalStep)
        {
            state.Status = OnboardingStatus.Completed;
            state.CurrentTopicKey = null;
            state.CurrentStepIndex = 0;
            state.HideResumeBanner = true;
        }
        else if (string.Equals(state.CurrentTopicKey, topicKey, StringComparison.OrdinalIgnoreCase))
        {
            var nextOpen = available.FirstOrDefault(t => !completed.Contains(t.Key));
            state.CurrentTopicKey = nextOpen?.Key;
            state.CurrentStepIndex = 0;
            if (state.Status == OnboardingStatus.InProgress)
            {
                state.Status = nextOpen is null ? OnboardingStatus.Completed : OnboardingStatus.Paused;
            }
        }

        state.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task DismissWelcomeAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await GetOrCreateTrackedStateAsync(db, userId, ct);

        if (state.Status == OnboardingStatus.NotStarted)
        {
            state.Status = OnboardingStatus.Dismissed;
            state.HideResumeBanner = true;
            state.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task HideResumeBannerAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await GetOrCreateTrackedStateAsync(db, userId, ct);

        state.HideResumeBanner = true;
        state.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task ResetProgressAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await GetOrCreateTrackedStateAsync(db, userId, ct);

        state.Status = OnboardingStatus.NotStarted;
        state.CurrentTopicKey = null;
        state.CurrentStepIndex = 0;
        state.CompletedTopicKeysCsv = string.Empty;
        state.HideResumeBanner = false;
        state.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
    }

    private static OnboardingOverview BuildOverview(
        UserOnboardingState? state,
        IReadOnlyList<OnboardingTopic> available)
    {
        var status = state?.Status ?? OnboardingStatus.NotStarted;
        var completed = ParseCompletedKeys(state?.CompletedTopicKeysCsv);
        var resumePosition = state is null ? null : ResolveSafeResumePosition(state, available);
        var hasStartedBefore = state is not null && (completed.Count > 0 || status != OnboardingStatus.NotStarted);

        var items = new List<OnboardingTopicProgress>(available.Count);
        foreach (var topic in available)
        {
            var isCompleted = completed.Contains(topic.Key);
            var isPausedHere = (status == OnboardingStatus.Paused || status == OnboardingStatus.InProgress)
                && resumePosition is not null
                && string.Equals(resumePosition.Topic.Key, topic.Key, StringComparison.OrdinalIgnoreCase);

            var isNew = !isCompleted && !isPausedHere && hasStartedBefore && status == OnboardingStatus.Completed;
            items.Add(new OnboardingTopicProgress(topic, isCompleted, isPausedHere, isNew));
        }

        var completedCount = items.Count(i => i.IsCompleted);

        return new OnboardingOverview(
            Status: status,
            Topics: items,
            CompletedCount: completedCount,
            TotalCount: available.Count,
            ResumePosition: resumePosition,
            HideResumeBanner: state?.HideResumeBanner ?? false);
    }

    private static OnboardingPosition? ResolveSafeResumePosition(
        UserOnboardingState state,
        IReadOnlyList<OnboardingTopic> available)
    {
        if (available.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(state.CurrentTopicKey))
        {
            var savedIndex = FindTopicIndex(available, state.CurrentTopicKey);
            if (savedIndex >= 0)
            {
                var topic = available[savedIndex];
                var clampedStep = Math.Clamp(state.CurrentStepIndex, 0, Math.Max(0, topic.Steps.Count - 1));
                return new OnboardingPosition(topic, clampedStep, savedIndex + 1, available.Count);
            }
        }

        var completed = ParseCompletedKeys(state.CompletedTopicKeysCsv);
        for (var i = 0; i < available.Count; i++)
        {
            if (!completed.Contains(available[i].Key))
            {
                return new OnboardingPosition(available[i], 0, i + 1, available.Count);
            }
        }

        return null;
    }

    private static OnboardingPosition CreatePosition(
        IReadOnlyList<OnboardingTopic> available,
        OnboardingTopic topic,
        int stepIndex)
    {
        var idx = FindTopicIndex(available, topic.Key);
        if (idx < 0)
        {
            idx = 0;
        }
        var clampedStep = Math.Clamp(stepIndex, 0, Math.Max(0, topic.Steps.Count - 1));
        return new OnboardingPosition(topic, clampedStep, idx + 1, available.Count);
    }

    private static int FindTopicIndex(IReadOnlyList<OnboardingTopic> available, string key)
    {
        for (var i = 0; i < available.Count; i++)
        {
            if (string.Equals(available[i].Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }

    private static async Task<UserOnboardingState> GetOrCreateTrackedStateAsync(
        ApplicationDbContext db,
        string userId,
        CancellationToken ct)
    {
        var state = await db.UserOnboardingStates.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (state is not null)
        {
            return state;
        }

        state = new UserOnboardingState
        {
            UserId = userId,
            Status = OnboardingStatus.NotStarted,
            UpdatedAtUtc = DateTime.UtcNow
        };
        db.UserOnboardingStates.Add(state);
        return state;
    }

    public static HashSet<string> ParseCompletedKeys(string? csv)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(csv))
        {
            return set;
        }

        foreach (var raw in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw.Length > 0)
            {
                set.Add(raw);
            }
        }

        return set;
    }

    private static string SerializeCompletedKeys(IEnumerable<string> keys)
        => string.Join(',', keys.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(k => k, StringComparer.OrdinalIgnoreCase));
}
