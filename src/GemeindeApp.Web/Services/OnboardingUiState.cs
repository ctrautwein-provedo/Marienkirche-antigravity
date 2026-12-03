using GemeindeApp.Infrastructure.Services;
using Microsoft.AspNetCore.Components;

namespace GemeindeApp.Web.Services;

public sealed class OnboardingUiState
{
    private readonly OnboardingService _service;
    private readonly NavigationManager _nav;

    private string? _loadedUserId;

    public OnboardingUiState(OnboardingService service, NavigationManager nav)
    {
        _service = service;
        _nav = nav;
    }

    public event Action? OnChange;

    public OnboardingOverview? Overview { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsSingleTopicMode { get; private set; }
    public IReadOnlyList<OnboardingTopic> ActiveTopics { get; private set; } = [];
    public int ActiveTopicIndex { get; private set; }
    public int ActiveStepIndex { get; private set; }
    public string? CompletionToast { get; private set; }

    public OnboardingTopic? CurrentTopic =>
        IsActive && ActiveTopicIndex >= 0 && ActiveTopicIndex < ActiveTopics.Count
            ? ActiveTopics[ActiveTopicIndex]
            : null;

    public OnboardingStep? CurrentStep =>
        CurrentTopic is not null && ActiveStepIndex >= 0 && ActiveStepIndex < CurrentTopic.Steps.Count
            ? CurrentTopic.Steps[ActiveStepIndex]
            : null;

    public string? ActiveHighlightHref => IsActive ? CurrentStep?.NavHighlightHref : null;

    public bool CanGoBack => IsActive && (ActiveStepIndex > 0 || (!IsSingleTopicMode && ActiveTopicIndex > 0));

    public bool IsLastStepOfRun
    {
        get
        {
            if (!IsActive || CurrentTopic is null)
            {
                return false;
            }

            var isLastStepInTopic = ActiveStepIndex >= CurrentTopic.Steps.Count - 1;
            if (IsSingleTopicMode)
            {
                return isLastStepInTopic;
            }

            return isLastStepInTopic && ActiveTopicIndex >= ActiveTopics.Count - 1;
        }
    }

    public int ProgressPercent
    {
        get
        {
            if (!IsActive || ActiveTopics.Count == 0)
            {
                return 0;
            }

            var totalSteps = ActiveTopics.Sum(t => t.Steps.Count);
            if (totalSteps == 0)
            {
                return 0;
            }

            var completedStepsBefore = 0;
            for (var i = 0; i < ActiveTopicIndex && i < ActiveTopics.Count; i++)
            {
                completedStepsBefore += ActiveTopics[i].Steps.Count;
            }

            var currentStepNumber = completedStepsBefore + ActiveStepIndex + 1;
            return (int)Math.Round(currentStepNumber * 100.0 / totalSteps);
        }
    }

    public static OnboardingCapabilities ToCapabilities(CurrentUserContext user) =>
        new(
            IsAdmin: user.IsAdmin,
            CanPlanWorship: user.CanPlanWorship,
            CanEditCms: user.CanEditCms,
            CanAccessKirchenvorstand: user.CanAccessKirchenvorstand);

    public async Task EnsureLoadedAsync(CurrentUserContext user, bool force = false)
    {
        if (!force && _loadedUserId == user.UserId && Overview is not null)
        {
            return;
        }

        _loadedUserId = user.UserId;
        Overview = await _service.GetOverviewAsync(user.UserId, ToCapabilities(user));
        NotifyChanged();
    }

    public async Task StartFullTourAsync(CurrentUserContext user, bool restart = false)
    {
        var capabilities = ToCapabilities(user);
        var topics = OnboardingCatalog.GetTopicsFor(capabilities);
        var pos = await _service.StartFullTourAsync(user.UserId, capabilities, restart);
        if (pos is null || topics.Count == 0)
        {
            return;
        }

        CompletionToast = null;
        IsSingleTopicMode = false;
        ActiveTopics = topics;
        ActiveTopicIndex = Math.Max(0, pos.TopicNumber - 1);
        ActiveStepIndex = pos.StepIndex;
        IsActive = true;

        Overview = await _service.GetOverviewAsync(user.UserId, capabilities);
        NavigateToCurrentStep();
        NotifyChanged();
    }

    public async Task ResumeAsync(CurrentUserContext user)
    {
        var capabilities = ToCapabilities(user);
        var topics = OnboardingCatalog.GetTopicsFor(capabilities);
        var pos = await _service.ResumeAsync(user.UserId, capabilities);
        if (pos is null || topics.Count == 0)
        {
            return;
        }

        CompletionToast = null;
        IsSingleTopicMode = false;
        ActiveTopics = topics;
        ActiveTopicIndex = Math.Max(0, pos.TopicNumber - 1);
        ActiveStepIndex = pos.StepIndex;
        IsActive = true;

        Overview = await _service.GetOverviewAsync(user.UserId, capabilities);
        NavigateToCurrentStep();
        NotifyChanged();
    }

    public async Task StartSingleTopicAsync(CurrentUserContext user, string topicKey, int startStepIndex = 0)
    {
        var capabilities = ToCapabilities(user);
        var topic = OnboardingCatalog.FindTopic(topicKey, capabilities);
        if (topic is null)
        {
            return;
        }

        CompletionToast = null;
        IsSingleTopicMode = true;
        ActiveTopics = [topic];
        ActiveTopicIndex = 0;
        ActiveStepIndex = Math.Clamp(startStepIndex, 0, Math.Max(0, topic.Steps.Count - 1));
        IsActive = true;

        Overview = await _service.GetOverviewAsync(user.UserId, capabilities);
        NavigateToCurrentStep();
        NotifyChanged();
    }

    public async Task NextStepAsync(CurrentUserContext user)
    {
        if (!IsActive || CurrentTopic is null)
        {
            return;
        }

        var capabilities = ToCapabilities(user);

        if (ActiveStepIndex + 1 < CurrentTopic.Steps.Count)
        {
            ActiveStepIndex++;
            if (!IsSingleTopicMode)
            {
                await _service.SaveStepAsync(user.UserId, CurrentTopic.Key, ActiveStepIndex);
            }
            Overview = await _service.GetOverviewAsync(user.UserId, capabilities);
            NavigateToCurrentStep();
            NotifyChanged();
            return;
        }

        var finishedTopic = CurrentTopic;

        if (IsSingleTopicMode)
        {
            await _service.CompleteTopicAsync(user.UserId, finishedTopic.Key, capabilities, isFullTourFinalStep: false);
            IsActive = false;
            IsSingleTopicMode = false;
            ActiveTopics = [];
            CompletionToast = $"Thema „{finishedTopic.Title}“ abgeschlossen.";
            Overview = await _service.GetOverviewAsync(user.UserId, capabilities);
            NotifyChanged();
            return;
        }

        if (ActiveTopicIndex + 1 < ActiveTopics.Count)
        {
            ActiveTopicIndex++;
            ActiveStepIndex = 0;
            var nextTopic = ActiveTopics[ActiveTopicIndex];
            await _service.SaveStepAsync(user.UserId, nextTopic.Key, 0, markCompletedTopicKey: finishedTopic.Key);
            Overview = await _service.GetOverviewAsync(user.UserId, capabilities);
            NavigateToCurrentStep();
            NotifyChanged();
            return;
        }

        await _service.CompleteTopicAsync(user.UserId, finishedTopic.Key, capabilities, isFullTourFinalStep: true);
        IsActive = false;
        ActiveTopics = [];
        CompletionToast = "Einführung abgeschlossen – du kannst jederzeit unter „🧭 Einführung & Hilfe“ einzelne Themen wiederholen.";
        Overview = await _service.GetOverviewAsync(user.UserId, capabilities);
        NotifyChanged();
    }

    public async Task PreviousStepAsync(CurrentUserContext user)
    {
        if (!CanGoBack || CurrentTopic is null)
        {
            return;
        }

        if (ActiveStepIndex > 0)
        {
            ActiveStepIndex--;
        }
        else if (!IsSingleTopicMode && ActiveTopicIndex > 0)
        {
            ActiveTopicIndex--;
            ActiveStepIndex = Math.Max(0, ActiveTopics[ActiveTopicIndex].Steps.Count - 1);
        }

        if (!IsSingleTopicMode && CurrentTopic is not null)
        {
            await _service.SaveStepAsync(user.UserId, CurrentTopic.Key, ActiveStepIndex);
            Overview = await _service.GetOverviewAsync(user.UserId, ToCapabilities(user));
        }

        NavigateToCurrentStep();
        NotifyChanged();
    }

    public async Task PauseAsync(CurrentUserContext user)
    {
        if (!IsActive || CurrentTopic is null)
        {
            return;
        }

        var topicKey = CurrentTopic.Key;
        var stepIndex = ActiveStepIndex;

        await _service.PauseAsync(user.UserId, topicKey, stepIndex);
        IsActive = false;
        IsSingleTopicMode = false;
        ActiveTopics = [];
        CompletionToast = null;

        Overview = await _service.GetOverviewAsync(user.UserId, ToCapabilities(user));
        NotifyChanged();
    }

    public async Task DismissWelcomeAsync(CurrentUserContext user)
    {
        await _service.DismissWelcomeAsync(user.UserId);
        Overview = await _service.GetOverviewAsync(user.UserId, ToCapabilities(user));
        NotifyChanged();
    }

    public async Task HideResumeBannerAsync(CurrentUserContext user)
    {
        await _service.HideResumeBannerAsync(user.UserId);
        Overview = await _service.GetOverviewAsync(user.UserId, ToCapabilities(user));
        NotifyChanged();
    }

    public async Task ResetProgressAsync(CurrentUserContext user)
    {
        await _service.ResetProgressAsync(user.UserId);
        IsActive = false;
        IsSingleTopicMode = false;
        ActiveTopics = [];
        CompletionToast = null;
        Overview = await _service.GetOverviewAsync(user.UserId, ToCapabilities(user));
        NotifyChanged();
    }

    public void ClearCompletionToast()
    {
        if (CompletionToast is null)
        {
            return;
        }

        CompletionToast = null;
        NotifyChanged();
    }

    public void NavigateToCurrentStep()
    {
        var route = CurrentStep?.Route;
        if (string.IsNullOrWhiteSpace(route))
        {
            return;
        }

        var currentRelative = "/" + _nav.ToBaseRelativePath(_nav.Uri).TrimStart('/');
        if (!string.Equals(currentRelative, route, StringComparison.OrdinalIgnoreCase))
        {
            _nav.NavigateTo(route);
        }
    }

    public bool IsOnCurrentStepRoute()
    {
        var route = CurrentStep?.Route;
        if (string.IsNullOrWhiteSpace(route))
        {
            return true;
        }

        var currentRelative = "/" + _nav.ToBaseRelativePath(_nav.Uri).TrimStart('/');
        var currentPathOnly = currentRelative.Split('?', '#')[0];
        var targetPathOnly = route.Split('?', '#')[0];
        return string.Equals(currentPathOnly, targetPathOnly, StringComparison.OrdinalIgnoreCase);
    }

    private void NotifyChanged() => OnChange?.Invoke();
}
