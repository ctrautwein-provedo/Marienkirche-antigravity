using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Xunit;

namespace GemeindeApp.Tests;

public class ChatServiceTests
{
    [Fact]
    public async Task MarkAsRead_NotifiesChatReadTopic_AndResetsUnreadCountAcrossChannels()
    {
        using var factory = new TestDbFactory();
        var admin = await factory.CreateUserAsync("u-chat-admin", "chatadmin@test.de", "Admin");
        var member = await factory.CreateUserAsync("u-chat-member", "chatmember@test.de", "Lukas");
        var notifier = new ParishLiveNotifier();
        var chat = new ChatService(factory, notifier);

        var receivedTopics = new List<string>();
        notifier.OnTopicChanged += topic => receivedTopics.Add(topic);

        var publicChannel = await chat.CreatePublicChannelAsync("Allgemein", "Gemeinde", isAdmin: true);
        var dmChannel = await chat.GetOrCreateDirectMessageAsync(admin.Id, member.Id);

        // Admin sends 1 message in public channel and 1 in DM -> member has 2 unread
        await chat.SendMessageAsync(publicChannel.Id, admin.Id, isAdmin: true, "Hallo Gemeinde!");
        await chat.SendMessageAsync(dmChannel.Id, admin.Id, isAdmin: true, "Hallo Lukas!");

        Assert.Equal(2, await chat.GetTotalUnreadCountAsync(member.Id, isAdmin: false));
        Assert.Equal(0, await chat.GetTotalUnreadCountAsync(admin.Id, isAdmin: true));

        // Member reads public channel -> unread drops to 1 and chat-read event fires for member
        receivedTopics.Clear();
        await chat.MarkAsReadAsync(publicChannel.Id, member.Id, isAdmin: false);

        Assert.Contains($"chat-read:{member.Id}:{publicChannel.Id}", receivedTopics);
        Assert.Equal(1, await chat.GetTotalUnreadCountAsync(member.Id, isAdmin: false));

        // Member reads DM channel -> unread drops to 0 and chat-read event fires
        receivedTopics.Clear();
        await chat.MarkAsReadAsync(dmChannel.Id, member.Id, isAdmin: false);

        Assert.Contains($"chat-read:{member.Id}:{dmChannel.Id}", receivedTopics);
        Assert.Equal(0, await chat.GetTotalUnreadCountAsync(member.Id, isAdmin: false));
    }
}
