using NewageLegal.Core.Models.Identity;

namespace NewageLegal.Core.Models.Calendar;

public class CalendarEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime Start { get; set; }
    public DateTime? End { get; set; }
    public bool IsAllDay { get; set; } = false;
    public CalendarEventType EventType { get; set; } = CalendarEventType.Other;
    public string ColorHex { get; set; } = "#696cff";
    public Guid? CaseId { get; set; }
    public Guid? ClientId { get; set; }
    public string? Location { get; set; }
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedByUserId { get; set; }

    // Navigation
    public ApplicationUser CreatedBy { get; set; } = null!;
    public Core.Case? Case { get; set; }
    public Core.Client? Client { get; set; }
}

public enum CalendarEventType
{
    Hearing = 0,
    Meeting = 1,
    Deadline = 2,
    Reminder = 3,
    CourtDate = 4,
    Other = 5
}
