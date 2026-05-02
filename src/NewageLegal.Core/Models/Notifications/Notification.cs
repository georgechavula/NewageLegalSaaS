using NewageLegal.Core.Models.Identity;

namespace NewageLegal.Core.Models.Notifications;

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public NotificationType NotificationType { get; set; }
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
    public bool IsRead { get; set; } = false;
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public ApplicationUser User { get; set; } = null!;
}

public enum NotificationType
{
    TaskAssigned = 0,
    TimesheetPending = 1,
    TimesheetApproved = 2,
    TimesheetRejected = 3,
    InvoiceSent = 4,
    CaseAssigned = 5,
    General = 6
}
