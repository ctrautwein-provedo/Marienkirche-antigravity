namespace GemeindeApp.Infrastructure.Realtime;

public sealed class ParishLiveNotifier
{
    public event Action<string>? OnTopicChanged;

    public void NotifyTopic(string topic) => OnTopicChanged?.Invoke(topic);

    public void NotifyWikiChanged(int pageId) => OnTopicChanged?.Invoke($"wiki:{pageId}");

    public void NotifyChatMessage(int channelId) => OnTopicChanged?.Invoke($"chat:{channelId}");

    public void NotifyWorshipChanged() => OnTopicChanged?.Invoke("worship");

    public void NotifyGroupsChanged() => OnTopicChanged?.Invoke("groups");

    public void NotifyCouncilChanged() => OnTopicChanged?.Invoke("council");
}
