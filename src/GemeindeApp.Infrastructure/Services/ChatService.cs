using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed record ChatChannelSummary(
    ChatChannel Channel,
    int UnreadCount,
    string DisplayTitle,
    ChatMessage? LastMessage);

public sealed class ChatService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly ParishLiveNotifier _notifier;

    public ChatService(IDbContextFactory<ApplicationDbContext> dbFactory, ParishLiveNotifier notifier)
    {
        _dbFactory = dbFactory;
        _notifier = notifier;
    }

    public async Task<IReadOnlyList<ChatChannelSummary>> GetChannelsForUserAsync(string userId, bool isAdmin, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var memberGroupIds = isAdmin
            ? new HashSet<int>()
            : (await db.GroupMemberships
                .Where(m => m.UserId == userId && m.Status == MembershipStatus.Active)
                .Select(m => m.GroupId)
                .ToListAsync(ct)).ToHashSet();

        var allChannels = await db.ChatChannels
            .Include(c => c.Group)
            .OrderBy(c => c.IsDirectMessage)
            .ThenBy(c => c.GroupId.HasValue)
            .ThenBy(c => c.Name)
            .ToListAsync(ct);

        var visibleChannels = allChannels.Where(c =>
            (!c.IsDirectMessage && !c.GroupId.HasValue)
            || (c.GroupId.HasValue && (isAdmin || memberGroupIds.Contains(c.GroupId.Value)))
            || (c.IsDirectMessage && (c.ParticipantOneId == userId || c.ParticipantTwoId == userId)))
            .ToList();

        var channelIds = visibleChannels.Select(c => c.Id).ToList();
        var receipts = await db.ChatReadReceipts
            .Where(r => r.UserId == userId && channelIds.Contains(r.ChannelId))
            .ToDictionaryAsync(r => r.ChannelId, r => r.LastReadAt, ct);

        var dmPartnerIds = visibleChannels
            .Where(c => c.IsDirectMessage)
            .Select(c => c.ParticipantOneId == userId ? c.ParticipantTwoId : c.ParticipantOneId)
            .Where(id => !string.IsNullOrEmpty(id))
            .Distinct()
            .ToList();

        var users = await db.Users
            .Where(u => dmPartnerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var summaries = new List<ChatChannelSummary>(visibleChannels.Count);
        foreach (var ch in visibleChannels)
        {
            var lastRead = receipts.TryGetValue(ch.Id, out var dt) ? dt : DateTime.MinValue;
            var unread = await db.ChatMessages
                .CountAsync(m => m.ChannelId == ch.Id && m.SentAt > lastRead && m.SenderUserId != userId, ct);

            var lastMessage = await db.ChatMessages
                .Include(m => m.SenderUser)
                .Where(m => m.ChannelId == ch.Id)
                .OrderByDescending(m => m.SentAt)
                .FirstOrDefaultAsync(ct);

            var title = ch.Name;
            if (ch.IsDirectMessage)
            {
                var partnerId = ch.ParticipantOneId == userId ? ch.ParticipantTwoId : ch.ParticipantOneId;
                title = partnerId is not null && users.TryGetValue(partnerId, out var partnerName)
                    ? partnerName
                    : "Direktnachricht";
            }

            summaries.Add(new ChatChannelSummary(ch, unread, title, lastMessage));
        }

        return summaries;
    }

    public async Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(int channelId, string userId, bool isAdmin, int take = 120, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsureCanAccessChannelAsync(db, channelId, userId, isAdmin, ct);

        var messages = await db.ChatMessages
            .Include(m => m.SenderUser)
            .Include(m => m.ReplyToMessage)
                .ThenInclude(r => r!.SenderUser)
            .Where(m => m.ChannelId == channelId)
            .OrderByDescending(m => m.SentAt)
            .Take(take)
            .ToListAsync(ct);

        messages.Reverse();
        return messages;
    }

    public async Task<ChatMessage> SendMessageAsync(
        int channelId,
        string userId,
        bool isAdmin,
        string content,
        int? replyToMessageId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new ArgumentException("Nachricht darf nicht leer sein.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsureCanAccessChannelAsync(db, channelId, userId, isAdmin, ct);

        var msg = new ChatMessage
        {
            ChannelId = channelId,
            SenderUserId = userId,
            Content = content.Trim(),
            ReplyToMessageId = replyToMessageId,
            SentAt = DateTime.UtcNow
        };
        db.ChatMessages.Add(msg);
        await UpsertReadReceiptAsync(db, channelId, userId, DateTime.UtcNow, ct);
        await db.SaveChangesAsync(ct);

        _notifier.NotifyChatMessage(channelId);
        _notifier.NotifyChatRead(userId, channelId);
        return msg;
    }

    public async Task MarkAsReadAsync(int channelId, string userId, bool isAdmin, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsureCanAccessChannelAsync(db, channelId, userId, isAdmin, ct);
        await UpsertReadReceiptAsync(db, channelId, userId, DateTime.UtcNow, ct);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyChatRead(userId, channelId);
    }

    public async Task<int> GetTotalUnreadCountAsync(string userId, bool isAdmin, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var memberGroupIds = isAdmin
            ? new HashSet<int>()
            : (await db.GroupMemberships
                .AsNoTracking()
                .Where(m => m.UserId == userId && m.Status == MembershipStatus.Active)
                .Select(m => m.GroupId)
                .ToListAsync(ct)).ToHashSet();

        var allChannels = await db.ChatChannels
            .AsNoTracking()
            .Select(c => new
            {
                c.Id,
                c.IsDirectMessage,
                c.GroupId,
                c.ParticipantOneId,
                c.ParticipantTwoId
            })
            .ToListAsync(ct);

        var visibleChannelIds = allChannels
            .Where(c =>
                (!c.IsDirectMessage && !c.GroupId.HasValue)
                || (c.GroupId.HasValue && (isAdmin || memberGroupIds.Contains(c.GroupId.Value)))
                || (c.IsDirectMessage && (c.ParticipantOneId == userId || c.ParticipantTwoId == userId)))
            .Select(c => c.Id)
            .ToList();

        if (visibleChannelIds.Count == 0)
        {
            return 0;
        }

        var receipts = await db.ChatReadReceipts
            .AsNoTracking()
            .Where(r => r.UserId == userId && visibleChannelIds.Contains(r.ChannelId))
            .ToDictionaryAsync(r => r.ChannelId, r => r.LastReadAt, ct);

        var candidateMessages = await db.ChatMessages
            .AsNoTracking()
            .Where(m => visibleChannelIds.Contains(m.ChannelId) && m.SenderUserId != userId)
            .Select(m => new { m.ChannelId, m.SentAt })
            .ToListAsync(ct);

        var totalUnread = 0;
        foreach (var msg in candidateMessages)
        {
            var lastRead = receipts.TryGetValue(msg.ChannelId, out var dt) ? dt : DateTime.MinValue;
            if (msg.SentAt > lastRead)
            {
                totalUnread++;
            }
        }

        return totalUnread;
    }

    public async Task<ChatChannel> CreatePublicChannelAsync(string name, string? topic, bool isAdmin, CancellationToken ct = default)
    {
        if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Nur Admins dürfen neue Themen-Kanäle anlegen.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var baseSlug = name.Trim().ToLowerInvariant().Replace(' ', '-');
        var slug = baseSlug;
        var i = 2;
        while (await db.ChatChannels.AnyAsync(c => c.Slug == slug, ct))
        {
            slug = $"{baseSlug}-{i++}";
        }

        var channel = new ChatChannel
        {
            Slug = slug,
            Name = name.Trim(),
            Topic = topic?.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        db.ChatChannels.Add(channel);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyChatMessage(channel.Id);
        return channel;
    }

    public async Task<ChatChannel> GetOrCreateDirectMessageAsync(string userId, string otherUserId, CancellationToken ct = default)
    {
        if (userId == otherUserId)
        {
            throw new InvalidOperationException("Direktnachrichten an sich selbst sind nicht vorgesehen.");
        }

        var (first, second) = string.CompareOrdinal(userId, otherUserId) < 0
            ? (userId, otherUserId)
            : (otherUserId, userId);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var existing = await db.ChatChannels.FirstOrDefaultAsync(
            c => c.IsDirectMessage && c.ParticipantOneId == first && c.ParticipantTwoId == second,
            ct);

        if (existing is not null) return existing;

        var channel = new ChatChannel
        {
            Slug = $"dm-{first}-{second}",
            Name = "Direktnachricht",
            IsDirectMessage = true,
            ParticipantOneId = first,
            ParticipantTwoId = second,
            CreatedAt = DateTime.UtcNow
        };
        db.ChatChannels.Add(channel);
        await db.SaveChangesAsync(ct);
        return channel;
    }

    private static async Task UpsertReadReceiptAsync(ApplicationDbContext db, int channelId, string userId, DateTime timestamp, CancellationToken ct)
    {
        var receipt = await db.ChatReadReceipts
            .FirstOrDefaultAsync(r => r.ChannelId == channelId && r.UserId == userId, ct);
        if (receipt is null)
        {
            db.ChatReadReceipts.Add(new ChatReadReceipt
            {
                ChannelId = channelId,
                UserId = userId,
                LastReadAt = timestamp
            });
        }
        else
        {
            receipt.LastReadAt = timestamp;
        }
    }

    private static async Task EnsureCanAccessChannelAsync(ApplicationDbContext db, int channelId, string userId, bool isAdmin, CancellationToken ct)
    {
        var ch = await db.ChatChannels.FindAsync([channelId], ct)
            ?? throw new InvalidOperationException("Chat-Kanal nicht gefunden.");

        if (ch.IsDirectMessage)
        {
            if (ch.ParticipantOneId != userId && ch.ParticipantTwoId != userId)
            {
                throw new UnauthorizedAccessException("Kein Zugriff auf diese Direktnachricht.");
            }
            return;
        }

        if (ch.GroupId.HasValue && !isAdmin)
        {
            var isMember = await db.GroupMemberships.AnyAsync(
                m => m.GroupId == ch.GroupId.Value && m.UserId == userId && m.Status == MembershipStatus.Active,
                ct);
            if (!isMember)
            {
                throw new UnauthorizedAccessException("Dieser Chat-Kanal ist nur für Mitglieder der Gruppe zugänglich.");
            }
        }
    }
}
