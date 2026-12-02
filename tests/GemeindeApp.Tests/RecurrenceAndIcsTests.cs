using GemeindeApp.Core.Calendar;
using GemeindeApp.Core.Entities;
using Xunit;

namespace GemeindeApp.Tests;

public class RecurrenceAndIcsTests
{
    [Fact]
    public void WeeklyRehearsal_ExpandsCorrectly_AndSkipsCancelledDates()
    {
        var ev = new CalendarEvent
        {
            Id = 7,
            Title = "Posaunenchor-Probe",
            Location = "Gemeindesaal",
            StartLocal = new DateTime(2026, 12, 1, 19, 30, 0),
            EndLocal = new DateTime(2026, 12, 1, 21, 0, 0),
            RecurrencePattern = RecurrencePattern.Weekly,
            RecurrenceUntil = new DateOnly(2026, 12, 29),
            CancelledDatesCsv = "2026-12-22"
        };

        var occs = RecurrenceEngine.ExpandEvent(ev, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(4, occs.Count);
        Assert.DoesNotContain(occs, o => o.OccurrenceDate == new DateOnly(2026, 12, 22));
        Assert.Contains(occs, o => o.OccurrenceDate == new DateOnly(2026, 12, 15));
    }

    [Fact]
    public void IcsCalendarBuilder_ProducesValidVCalendarOutput()
    {
        var occ = new CalendarOccurrence(
            SourceKey: "ws-1",
            CalendarEventId: null,
            WorshipServiceId: 1,
            GroupId: null,
            GroupName: null,
            Title: "Gottesdienst mit Abendmahl",
            Description: "2. Advent",
            Location: "St.-Marien-Kirche",
            StartLocal: new DateTime(2026, 12, 6, 10, 0, 0),
            EndLocal: new DateTime(2026, 12, 6, 11, 15, 0),
            AllDay: false,
            IsWorshipService: true,
            IsRecurring: false,
            CategoryLabel: "Gottesdienst",
            Badges: ["Gottesdienst", "Abendmahl"],
            MusicSummary: "Posaunenchor",
            PastorSummary: "Pfarrer Lindner",
            OccurrenceDate: new DateOnly(2026, 12, 6));

        var ics = IcsCalendarBuilder.BuildIcs("Kirchgemeinde St. Marien", [occ]);

        Assert.Contains("BEGIN:VCALENDAR", ics);
        Assert.Contains("BEGIN:VEVENT", ics);
        Assert.Contains("SUMMARY:Gottesdienst mit Abendmahl", ics);
        Assert.Contains("LOCATION:St.-Marien-Kirche", ics);
        Assert.Contains("END:VCALENDAR", ics);
    }
}
