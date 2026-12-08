using GemeindeApp.Infrastructure.Realtime;
using Xunit;

namespace GemeindeApp.Tests;

public class ParishLiveNotifierTests
{
    [Fact]
    public void ThrowingListener_DoesNotPreventOtherListenersFromReceivingTopic()
    {
        var notifier = new ParishLiveNotifier();
        var receivedBySecond = new List<string>();

        notifier.OnTopicChanged += _ => throw new ObjectDisposedException("DisconnectedCircuit");
        notifier.OnTopicChanged += topic => receivedBySecond.Add(topic);

        notifier.NotifyChatMessage(42);
        notifier.NotifyChatRead("user-1", 42);
        notifier.NotifyWikiChanged(7);
        notifier.NotifyGroupsChanged();
        notifier.NotifyWorshipChanged();
        notifier.NotifyCouncilChanged();

        Assert.Equal(
            ["chat:42", "chat-read:user-1:42", "wiki:7", "groups", "worship", "council"],
            receivedBySecond);
    }
}
