using GemeindeApp.Core.Calendar;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed class GroupService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly ParishLiveNotifier _notifier;

    public GroupService(IDbContextFactory<ApplicationDbContext> dbFactory, ParishLiveNotifier notifier)
    {
        _dbFactory = dbFactory;
        _notifier = notifier;
    }

    public async Task<IReadOnlyList<ParishGroup>> GetAllGroupsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.ParishGroups
            .Include(g => g.Memberships)
                .ThenInclude(m => m.User)
            .OrderBy(g => g.Name)
            .ToListAsync(ct);
    }

    public async Task<ParishGroup?> GetGroupDetailsAsync(int groupId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.ParishGroups
            .Include(g => g.Memberships.OrderByDescending(m => m.Role).ThenBy(m => m.JoinedAt))
                .ThenInclude(m => m.User)
            .Include(g => g.Events.OrderBy(e => e.StartLocal))
                .ThenInclude(e => e.Rsvps)
            .Include(g => g.WikiPages.OrderBy(w => w.Title))
            .Include(g => g.ChatChannels)
            .FirstOrDefaultAsync(g => g.Id == groupId, ct);
    }

    public async Task<bool> IsGroupLeaderOrAdminAsync(int groupId, string userId, bool isAdmin, CancellationToken ct = default)
    {
        if (isAdmin) return true;

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.GroupMemberships.AnyAsync(
            m => m.GroupId == groupId
                 && m.UserId == userId
                 && m.Status == MembershipStatus.Active
                 && m.Role == GroupMemberRole.Leader,
            ct);
    }

    public async Task<bool> IsActiveMemberOrAdminAsync(int groupId, string userId, bool isAdmin, CancellationToken ct = default)
    {
        if (isAdmin) return true;

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.GroupMemberships.AnyAsync(
            m => m.GroupId == groupId
                 && m.UserId == userId
                 && m.Status == MembershipStatus.Active,
            ct);
    }

    public async Task<ParishGroup> CreateGroupAsync(
        string name,
        string description,
        GroupCategory category,
        GroupJoinMode joinMode,
        string? regularScheduleText,
        string? meetingPlace,
        string creatorUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Nur Admins können neue Gruppen anlegen.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var group = new ParishGroup
        {
            Name = name.Trim(),
            Description = description.Trim(),
            Category = category,
            JoinMode = joinMode,
            IsOpen = joinMode == GroupJoinMode.Open,
            RegularScheduleText = regularScheduleText?.Trim(),
            MeetingPlace = meetingPlace?.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        db.ParishGroups.Add(group);
        await db.SaveChangesAsync(ct);

        db.GroupMemberships.Add(new GroupMembership
        {
            GroupId = group.Id,
            UserId = creatorUserId,
            Role = GroupMemberRole.Leader,
            Status = MembershipStatus.Active,
            JoinedAt = DateTime.UtcNow
        });

        db.ChatChannels.Add(new ChatChannel
        {
            Slug = $"gruppe-{group.Id}",
            Name = group.Name,
            Topic = $"Gruppenchat für {group.Name}",
            GroupId = group.Id,
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
        return group;
    }

    public async Task UpdateGroupAsync(
        int groupId,
        string name,
        string description,
        GroupCategory category,
        GroupJoinMode joinMode,
        string? regularScheduleText,
        string? meetingPlace,
        string actorUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        if (!await IsGroupLeaderOrAdminAsync(groupId, actorUserId, isAdmin, ct))
        {
            throw new UnauthorizedAccessException("Keine Berechtigung zum Bearbeiten dieser Gruppe.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var group = await db.ParishGroups.FindAsync([groupId], ct)
            ?? throw new InvalidOperationException("Gruppe nicht gefunden.");

        group.Name = name.Trim();
        group.Description = description.Trim();
        group.Category = category;
        group.JoinMode = joinMode;
        group.IsOpen = joinMode == GroupJoinMode.Open;
        group.RegularScheduleText = regularScheduleText?.Trim();
        group.MeetingPlace = meetingPlace?.Trim();

        var channel = await db.ChatChannels.FirstOrDefaultAsync(c => c.GroupId == groupId, ct);
        if (channel is not null)
        {
            channel.Name = group.Name;
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
    }

    public async Task<MembershipStatus> JoinOrRequestGroupAsync(int groupId, string userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var group = await db.ParishGroups.FindAsync([groupId], ct)
            ?? throw new InvalidOperationException("Gruppe nicht gefunden.");

        var existing = await db.GroupMemberships
            .FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

        if (existing is not null)
        {
            return existing.Status;
        }

        if (group.JoinMode == GroupJoinMode.InviteOnly)
        {
            throw new InvalidOperationException("Diese Gruppe ist nur auf Einladung zugänglich. Beitrittsanfragen sind nicht möglich.");
        }

        var status = group.JoinMode == GroupJoinMode.Open ? MembershipStatus.Active : MembershipStatus.Pending;
        db.GroupMemberships.Add(new GroupMembership
        {
            GroupId = groupId,
            UserId = userId,
            Role = GroupMemberRole.Member,
            Status = status,
            JoinedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
        return status;
    }

    public async Task LeaveGroupAsync(int groupId, string userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var membership = await db.GroupMemberships
            .FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

        if (membership is null) return;

        if (membership.Role == GroupMemberRole.Leader)
        {
            var otherLeaders = await db.GroupMemberships.CountAsync(
                m => m.GroupId == groupId && m.UserId != userId && m.Role == GroupMemberRole.Leader && m.Status == MembershipStatus.Active,
                ct);
            if (otherLeaders == 0)
            {
                throw new InvalidOperationException("Sie sind die einzige Gruppenleitung. Bitte ernennen Sie zuerst eine weitere Gruppenleitung.");
            }
        }

        db.GroupMemberships.Remove(membership);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
    }

    public async Task ApproveMembershipAsync(int groupId, string targetUserId, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        if (!await IsGroupLeaderOrAdminAsync(groupId, actorUserId, isAdmin, ct))
        {
            throw new UnauthorizedAccessException("Nur Gruppenleiter oder Admins dürfen Anfragen bestätigen.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var membership = await db.GroupMemberships
            .FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == targetUserId, ct)
            ?? throw new InvalidOperationException("Anfrage nicht gefunden.");

        membership.Status = MembershipStatus.Active;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
    }

    public async Task AddMemberDirectlyAsync(int groupId, string targetUserId, GroupMemberRole role, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        if (!await IsGroupLeaderOrAdminAsync(groupId, actorUserId, isAdmin, ct))
        {
            throw new UnauthorizedAccessException("Nur Gruppenleiter oder Admins dürfen Mitglieder hinzufügen.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var existing = await db.GroupMemberships
            .FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == targetUserId, ct);

        if (existing is null)
        {
            db.GroupMemberships.Add(new GroupMembership
            {
                GroupId = groupId,
                UserId = targetUserId,
                Role = role,
                Status = MembershipStatus.Active,
                JoinedAt = DateTime.UtcNow
            });
        }
        else
        {
            existing.Status = MembershipStatus.Active;
            existing.Role = role;
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
    }

    public async Task SetMemberRoleAsync(int groupId, string targetUserId, GroupMemberRole newRole, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        if (!await IsGroupLeaderOrAdminAsync(groupId, actorUserId, isAdmin, ct))
        {
            throw new UnauthorizedAccessException("Nur Gruppenleiter oder Admins dürfen Rollen ändern.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var membership = await db.GroupMemberships
            .FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == targetUserId && m.Status == MembershipStatus.Active, ct)
            ?? throw new InvalidOperationException("Mitgliedschaft nicht gefunden.");

        if (membership.Role == GroupMemberRole.Leader && newRole == GroupMemberRole.Member && !isAdmin)
        {
            var leaderCount = await db.GroupMemberships.CountAsync(
                m => m.GroupId == groupId && m.Role == GroupMemberRole.Leader && m.Status == MembershipStatus.Active,
                ct);
            if (leaderCount <= 1)
            {
                throw new InvalidOperationException("Mindestens eine Gruppenleitung muss erhalten bleiben.");
            }
        }

        membership.Role = newRole;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
    }

    public async Task RemoveMemberAsync(int groupId, string targetUserId, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        if (!await IsGroupLeaderOrAdminAsync(groupId, actorUserId, isAdmin, ct))
        {
            throw new UnauthorizedAccessException("Nur Gruppenleiter oder Admins dürfen Mitglieder entfernen.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var membership = await db.GroupMemberships
            .FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == targetUserId, ct);
        if (membership is null) return;

        if (membership.Role == GroupMemberRole.Leader && !isAdmin)
        {
            var leaderCount = await db.GroupMemberships.CountAsync(
                m => m.GroupId == groupId && m.Role == GroupMemberRole.Leader && m.Status == MembershipStatus.Active,
                ct);
            if (leaderCount <= 1)
            {
                throw new InvalidOperationException("Die letzte Gruppenleitung kann nicht entfernt werden.");
            }
        }

        db.GroupMemberships.Remove(membership);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
    }

    public async Task<CalendarEvent> CreateGroupOrParishEventAsync(
        int? groupId,
        string title,
        string? description,
        string? location,
        DateTime startLocal,
        DateTime endLocal,
        bool allDay,
        EventCategory category,
        bool isPublicToParish,
        RecurrencePattern recurrencePattern,
        DateOnly? recurrenceUntil,
        string actorUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        if (groupId.HasValue)
        {
            if (!await IsGroupLeaderOrAdminAsync(groupId.Value, actorUserId, isAdmin, ct))
            {
                throw new UnauthorizedAccessException("Nur Gruppenleiter oder Admins können Gruppentermine erstellen.");
            }
        }
        else if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Nur Admins können allgemeine Gemeindetermine erstellen.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ev = new CalendarEvent
        {
            GroupId = groupId,
            Title = title.Trim(),
            Description = description?.Trim(),
            Location = location?.Trim(),
            StartLocal = startLocal,
            EndLocal = endLocal > startLocal ? endLocal : startLocal.AddHours(1),
            AllDay = allDay,
            Category = category,
            IsPublicToParish = groupId is null || isPublicToParish,
            RecurrencePattern = recurrencePattern,
            RecurrenceUntil = recurrenceUntil,
            CreatedByUserId = actorUserId
        };

        db.CalendarEvents.Add(ev);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
        return ev;
    }

    public async Task ToggleCancelledOccurrenceAsync(int eventId, DateOnly date, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ev = await db.CalendarEvents.FindAsync([eventId], ct)
            ?? throw new InvalidOperationException("Termin nicht gefunden.");

        if (ev.GroupId.HasValue)
        {
            if (!await IsGroupLeaderOrAdminAsync(ev.GroupId.Value, actorUserId, isAdmin, ct))
            {
                throw new UnauthorizedAccessException("Keine Berechtigung.");
            }
        }
        else if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Keine Berechtigung.");
        }

        var dates = RecurrenceEngine.ParseCancelledDates(ev.CancelledDatesCsv);
        if (!dates.Remove(date))
        {
            dates.Add(date);
        }

        ev.CancelledDatesCsv = RecurrenceEngine.FormatCancelledDates(dates);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
    }

    public async Task DeleteEventAsync(int eventId, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ev = await db.CalendarEvents.FindAsync([eventId], ct);
        if (ev is null) return;

        if (ev.GroupId.HasValue)
        {
            if (!await IsGroupLeaderOrAdminAsync(ev.GroupId.Value, actorUserId, isAdmin, ct))
            {
                throw new UnauthorizedAccessException("Keine Berechtigung.");
            }
        }
        else if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Keine Berechtigung.");
        }

        db.CalendarEvents.Remove(ev);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyGroupsChanged();
    }

    public async Task SetRsvpAsync(int calendarEventId, DateOnly occurrenceDate, string userId, RsvpStatus status, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var existing = await db.EventRsvps
            .FirstOrDefaultAsync(r => r.CalendarEventId == calendarEventId && r.OccurrenceDate == occurrenceDate && r.UserId == userId, ct);

        if (existing is null)
        {
            db.EventRsvps.Add(new EventRsvp
            {
                CalendarEventId = calendarEventId,
                OccurrenceDate = occurrenceDate,
                UserId = userId,
                Status = status
            });
        }
        else
        {
            existing.Status = status;
        }

        await db.SaveChangesAsync(ct);
    }
}
