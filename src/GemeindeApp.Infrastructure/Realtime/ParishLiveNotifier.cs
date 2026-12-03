namespace GemeindeApp.Infrastructure.Realtime;

public sealed class ParishLiveNotifier
{
    public event Action<string>? OnTopicChanged;

    public void NotifyTopic(string topic)
    {
        var handlers = OnTopicChanged?.GetInvocationList();
        if (handlers is null) return;

        foreach (var handler in handlers)
        {
            if (handler is Action<string> action)
            {
                try
                {
                    action(topic);
                }
                catch
                {
                    // Isolate disposed/disconnected Blazor circuit listeners
                }
            }
        }
    }

    public void NotifyWikiChanged(int pageId) => NotifyTopic($"wiki:{pageId}");

    public void NotifyChatMessage(int channelId) => NotifyTopic($"chat:{channelId}");

    public void NotifyChatRead(string userId, int channelId) => NotifyTopic($"chat-read:{userId}:{channelId}");

    public void NotifyWorshipChanged() => NotifyTopic("worship");

    public void NotifyGroupsChanged() => NotifyTopic("groups");

    public void NotifyCouncilChanged() => NotifyTopic("council");
}
