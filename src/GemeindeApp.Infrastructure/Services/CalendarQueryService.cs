using GemeindeApp.Core.Calendar;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed class CalendarQueryService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;

    public CalendarQueryService(IDbContextFactory<ApplicationDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<CalendarOccurrence>> GetOccurrencesForUserAsync(
        string? userId,
        bool isAdmin,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        HashSet<int> memberGroupIds = [];
        if (!string.IsNullOrEmpty(userId) && !isAdmin)
        {
            var ids = await db.GroupMemberships
                .Where(m => m.UserId == userId && m.Status == MembershipStatus.Active)
                .Select(m => m.GroupId)
                .ToListAsync(ct);
            memberGroupIds = ids.ToHashSet();
        }

        var events = await db.CalendarEvents
            .Include(e => e.Group)
            .ToListAsync(ct);

        var occurrences = new List<CalendarOccurrence>();

        foreach (var ev in events)
        {
            var visible = ev.GroupId is null
                || ev.IsPublicToParish
                || isAdmin
                || memberGroupIds.Contains(ev.GroupId.Value);

            if (!visible) continue;

            occurrences.AddRange(RecurrenceEngine.ExpandEvent(ev, rangeStart, rangeEnd));
        }

        var rangeStartDt = rangeStart.ToDateTime(TimeOnly.MinValue);
        var rangeEndDt = rangeEnd.ToDateTime(TimeOnly.MaxValue);

        var services = await db.WorshipServices
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedUser)
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedGroup)
            .Where(s => s.StartLocal >= rangeStartDt && s.StartLocal <= rangeEndDt)
            .ToListAsync(ct);

        occurrences.AddRange(services.Select(RecurrenceEngine.FromWorshipService));

        return occurrences.OrderBy(o => o.StartLocal).ToList();
    }
}
