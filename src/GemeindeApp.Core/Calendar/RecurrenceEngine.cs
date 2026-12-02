using System.Globalization;
using GemeindeApp.Core.Entities;

namespace GemeindeApp.Core.Calendar;

public sealed record CalendarOccurrence(
    string SourceKey,
    int? CalendarEventId,
    int? WorshipServiceId,
    int? GroupId,
    string? GroupName,
    string Title,
    string? Description,
    string? Location,
    DateTime StartLocal,
    DateTime EndLocal,
    bool AllDay,
    bool IsWorshipService,
    bool IsRecurring,
    string CategoryLabel,
    IReadOnlyList<string> Badges,
    string? MusicSummary,
    string? PastorSummary,
    DateOnly OccurrenceDate);

public static class RecurrenceEngine
{
    public static HashSet<DateOnly> ParseCancelledDates(string? csv)
    {
        var set = new HashSet<DateOnly>();
        if (string.IsNullOrWhiteSpace(csv))
        {
            return set;
        }

        foreach (var raw in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                set.Add(date);
            }
        }

        return set;
    }

    public static string FormatCancelledDates(IEnumerable<DateOnly> dates)
    {
        return string.Join(',', dates.Distinct().OrderBy(d => d).Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
    }

    public static IReadOnlyList<CalendarOccurrence> ExpandEvent(
        CalendarEvent ev,
        DateOnly rangeStart,
        DateOnly rangeEnd)
    {
        var results = new List<CalendarOccurrence>();
        if (rangeEnd < rangeStart)
        {
            return results;
        }

        var duration = ev.EndLocal > ev.StartLocal
            ? ev.EndLocal - ev.StartLocal
            : TimeSpan.FromHours(1);

        var startDate = DateOnly.FromDateTime(ev.StartLocal);
        var effectiveEnd = ev.RecurrenceUntil.HasValue && ev.RecurrenceUntil.Value < rangeEnd
            ? ev.RecurrenceUntil.Value
            : rangeEnd;

        var cancelled = ParseCancelledDates(ev.CancelledDatesCsv);
        var badges = new List<string>();
        if (ev.RecurrencePattern != RecurrencePattern.None)
        {
            badges.Add("Serie");
        }
        if (ev.Group is not null)
        {
            badges.Add(ev.Group.Name);
        }

        if (ev.RecurrencePattern == RecurrencePattern.None)
        {
            if (startDate >= rangeStart && startDate <= rangeEnd && !cancelled.Contains(startDate))
            {
                results.Add(CreateOccurrence(ev, startDate, duration, badges));
            }
            return results;
        }

        var current = startDate;
        var guard = 0;
        while (current <= effectiveEnd && guard < 1500)
        {
            guard++;
            if (current >= rangeStart && !cancelled.Contains(current))
            {
                results.Add(CreateOccurrence(ev, current, duration, badges));
            }

            current = AdvanceDate(startDate, current, ev.RecurrencePattern);
        }

        return results;
    }

    public static CalendarOccurrence FromWorshipService(WorshipService ws)
    {
        var badges = new List<string> { "Gottesdienst" };
        if (ws.HasCommunion) badges.Add("Abendmahl");
        if (ws.HasBaptism) badges.Add("Taufe");
        if (ws.IsFamilyService) badges.Add("Familie");
        if (ws.HasChurchCoffee) badges.Add("Kirchenkaffee");
        if (!string.IsNullOrWhiteSpace(ws.SpecialFeatures)) badges.Add(ws.SpecialFeatures);

        var pastor = ws.Assignments
            .Where(a => a.RoleType == ServiceRoleType.Pfarrperson)
            .Select(FormatAssignee)
            .FirstOrDefault(s => !string.IsNullOrEmpty(s));

        var musicList = ws.Assignments
            .Where(a => a.RoleType == ServiceRoleType.Musik)
            .Select(FormatAssignee)
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();

        var music = musicList.Count > 0 ? string.Join(", ", musicList) : null;

        return new CalendarOccurrence(
            SourceKey: $"ws-{ws.Id}",
            CalendarEventId: null,
            WorshipServiceId: ws.Id,
            GroupId: null,
            GroupName: null,
            Title: ws.Title,
            Description: ws.LiturgicalDay,
            Location: ws.Location,
            StartLocal: ws.StartLocal,
            EndLocal: ws.EndLocal,
            AllDay: false,
            IsWorshipService: true,
            IsRecurring: false,
            CategoryLabel: "Gottesdienst",
            Badges: badges,
            MusicSummary: music,
            PastorSummary: pastor,
            OccurrenceDate: DateOnly.FromDateTime(ws.StartLocal));
    }

    private static string? FormatAssignee(ServiceAssignment a)
    {
        if (a.AssignedGroup is not null) return a.AssignedGroup.Name;
        if (a.AssignedUser is not null) return a.AssignedUser.DisplayName;
        return null;
    }

    private static CalendarOccurrence CreateOccurrence(
        CalendarEvent ev,
        DateOnly date,
        TimeSpan duration,
        IReadOnlyList<string> badges)
    {
        var startLocal = date.ToDateTime(TimeOnly.FromDateTime(ev.StartLocal));
        var endLocal = startLocal.Add(duration);

        return new CalendarOccurrence(
            SourceKey: $"ev-{ev.Id}-{date:yyyyMMdd}",
            CalendarEventId: ev.Id,
            WorshipServiceId: null,
            GroupId: ev.GroupId,
            GroupName: ev.Group?.Name,
            Title: ev.Title,
            Description: ev.Description,
            Location: ev.Location,
            StartLocal: startLocal,
            EndLocal: endLocal,
            AllDay: ev.AllDay,
            IsWorshipService: false,
            IsRecurring: ev.RecurrencePattern != RecurrencePattern.None,
            CategoryLabel: ev.Category.ToString(),
            Badges: badges,
            MusicSummary: null,
            PastorSummary: null,
            OccurrenceDate: date);
    }

    private static DateOnly AdvanceDate(DateOnly anchor, DateOnly current, RecurrencePattern pattern)
    {
        return pattern switch
        {
            RecurrencePattern.Weekly => current.AddDays(7),
            RecurrencePattern.BiWeekly => current.AddDays(14),
            RecurrencePattern.MonthlyDate => AdvanceMonthlyDate(anchor, current),
            RecurrencePattern.MonthlyNthWeekday => AdvanceMonthlyNthWeekday(anchor, current),
            _ => current.AddYears(100)
        };
    }

    private static DateOnly AdvanceMonthlyDate(DateOnly anchor, DateOnly current)
    {
        var nextMonth = new DateOnly(current.Year, current.Month, 1).AddMonths(1);
        var day = Math.Min(anchor.Day, DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month));
        return new DateOnly(nextMonth.Year, nextMonth.Month, day);
    }

    private static DateOnly AdvanceMonthlyNthWeekday(DateOnly anchor, DateOnly current)
    {
        var nth = (anchor.Day - 1) / 7 + 1;
        var targetDow = anchor.DayOfWeek;
        var nextMonth = new DateOnly(current.Year, current.Month, 1).AddMonths(1);
        var daysInMonth = DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month);

        var matches = new List<DateOnly>();
        for (var d = 1; d <= daysInMonth; d++)
        {
            var candidate = new DateOnly(nextMonth.Year, nextMonth.Month, d);
            if (candidate.DayOfWeek == targetDow)
            {
                matches.Add(candidate);
            }
        }

        return matches[Math.Min(nth - 1, matches.Count - 1)];
    }
}
