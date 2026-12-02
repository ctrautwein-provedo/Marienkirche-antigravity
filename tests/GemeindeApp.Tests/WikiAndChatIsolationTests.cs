using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GemeindeApp.Tests;

public class WikiAndChatIsolationTests
{
    [Fact]
    public async Task ClosedGroupWikiAndChat_BlockNonMembers_AndAllowMembers()
    {
        using var factory = new TestDbFactory();
        var notifier = new ParishLiveNotifier();
        var leader = await factory.CreateUserAsync("u-lead", "lead@test.de", "Leitung");
        var outsider = await factory.CreateUserAsync("u-out", "out@test.de", "Außenstehend");

        var groupSvc = new GroupService(factory, notifier);
        var wikiSvc = new WikiService(factory, notifier);
        var chatSvc = new ChatService(factory, notifier);

        var posaunen = await groupSvc.CreateGroupAsync("Posaunenchor", "Bläser", GroupCategory.Musik, GroupJoinMode.RequestToJoin, null, null, leader.Id, isAdmin: true);
        var page = await wikiSvc.CreatePageAsync("Interner Notenplan", "Musik", "Streng vertraulich", posaunen.Id, enableBuffetList: true, "Aufbau", leader.Id, isAdmin: false);

        // Non-member cannot read group wiki
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            wikiSvc.GetPageBySlugAsync(page.Slug, outsider.Id, isAdmin: false));

        // Non-member cannot see or post to group chat channel
        var channelsForOutsider = await chatSvc.GetChannelsForUserAsync(outsider.Id, isAdmin: false);
        Assert.DoesNotContain(channelsForOutsider, c => c.Channel.GroupId == posaunen.Id);

        var channelsForLeader = await chatSvc.GetChannelsForUserAsync(leader.Id, isAdmin: false);
        var groupChannel = Assert.Single(channelsForLeader, c => c.Channel.GroupId == posaunen.Id);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            chatSvc.SendMessageAsync(groupChannel.Channel.Id, outsider.Id, isAdmin: false, "Hallo?"));

        await chatSvc.SendMessageAsync(groupChannel.Channel.Id, leader.Id, isAdmin: false, "Probe um 19:30");
        var messages = await chatSvc.GetMessagesAsync(groupChannel.Channel.Id, leader.Id, isAdmin: false);
        Assert.Single(messages);
    }

    [Fact]
    public async Task BuffetItem_CanBeClaimedOnce_AndPreventsDoubleClaim()
    {
        using var factory = new TestDbFactory();
        var notifier = new ParishLiveNotifier();
        var u1 = await factory.CreateUserAsync("u-1", "u1@test.de", "Anna");
        var u2 = await factory.CreateUserAsync("u-2", "u2@test.de", "Ben");

        var wikiSvc = new WikiService(factory, notifier);
        var page = await wikiSvc.CreatePageAsync("Buffet", "Fest", "Text", null, enableBuffetList: true, "Buffet", u1.Id, isAdmin: false);
        await wikiSvc.AddBuffetItemAsync(page.Id, "Nudelsalat", "vegetarisch", claimImmediately: false, u1.Id, u1.DisplayName, isAdmin: false);

        var loaded = await wikiSvc.GetPageBySlugAsync(page.Slug, u1.Id, isAdmin: false);
        var item = Assert.Single(loaded!.BuffetItems);

        await wikiSvc.ClaimBuffetItemAsync(item.Id, u1.Id, u1.DisplayName, null, isAdmin: false);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            wikiSvc.ClaimBuffetItemAsync(item.Id, u2.Id, u2.DisplayName, null, isAdmin: false));
    }

    [Fact]
    public async Task DeletePage_AllowsAdmin_AndBlocksNonAdmin()
    {
        using var factory = new TestDbFactory();
        await using (var fkDb = factory.CreateDbContext())
        {
            await fkDb.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = ON;");
        }

        var notifier = new ParishLiveNotifier();
        var author = await factory.CreateUserAsync("u-author", "author@test.de", "Autor");
        var wikiSvc = new WikiService(factory, notifier);

        var page = await wikiSvc.CreatePageAsync(
            "Löschtest", "Allgemein", "Inhalt", null, enableBuffetList: true, "Liste", author.Id, isAdmin: false);
        await wikiSvc.AddBuffetItemAsync(page.Id, "Kaffee", null, claimImmediately: false, author.Id, author.DisplayName, isAdmin: false);
        await wikiSvc.UpdatePageAsync(page.Id, "Löschtest", "Allgemein", "Inhalt v2", true, "Liste", "Update", author.Id, isAdmin: false);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            wikiSvc.DeletePageAsync(page.Id, isAdmin: false));

        var stillExists = await wikiSvc.GetPageBySlugAsync(page.Slug, author.Id, isAdmin: false);
        Assert.NotNull(stillExists);

        await wikiSvc.DeletePageAsync(page.Id, isAdmin: true);

        var deleted = await wikiSvc.GetPageBySlugAsync(page.Slug, author.Id, isAdmin: true);
        Assert.Null(deleted);
    }

    [Fact]
    public void ParishLiveNotifier_IsolatesThrowingSubscriber_AndDeliversToHealthySubscribers()
    {
        var notifier = new ParishLiveNotifier();
        var healthyTopic = "";

        notifier.OnTopicChanged += _ => throw new ObjectDisposedException("DisposedComponent");
        notifier.OnTopicChanged += topic => healthyTopic = topic;

        notifier.NotifyWikiChanged(42);

        Assert.Equal("wiki:42", healthyTopic);
    }
}
