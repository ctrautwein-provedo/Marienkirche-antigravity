namespace GemeindeApp.Core.Entities;

public enum EventCategory
{
    Gemeinde = 0,
    Gruppe = 1,
    Konzert = 2,
    Sitzung = 3,
    Freizeit = 4
}

public enum RecurrencePattern
{
    None = 0,
    Weekly = 1,
    BiWeekly = 2,
    MonthlyDate = 3,
    MonthlyNthWeekday = 4
}

public enum RsvpStatus
{
    Attending = 0,
    Maybe = 1,
    Declined = 2
}

public class CalendarEvent
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Location { get; set; }
    public DateTime StartLocal { get; set; }
    public DateTime EndLocal { get; set; }
    public bool AllDay { get; set; }
    public EventCategory Category { get; set; } = EventCategory.Gemeinde;
    public int? GroupId { get; set; }
    public ParishGroup? Group { get; set; }
    public bool IsPublicToParish { get; set; } = true;
    public RecurrencePattern RecurrencePattern { get; set; } = RecurrencePattern.None;
    public DateOnly? RecurrenceUntil { get; set; }
    public string? CancelledDatesCsv { get; set; }
    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }

    public ICollection<EventRsvp> Rsvps { get; set; } = new List<EventRsvp>();
}

public class EventRsvp
{
    public int Id { get; set; }
    public int CalendarEventId { get; set; }
    public CalendarEvent CalendarEvent { get; set; } = null!;
    public DateOnly OccurrenceDate { get; set; }
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public RsvpStatus Status { get; set; } = RsvpStatus.Attending;
}
