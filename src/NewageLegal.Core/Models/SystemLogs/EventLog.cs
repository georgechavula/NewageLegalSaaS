namespace NewageLegal.Core.Models.SystemLogs;

public class EventLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime EventDate { get; set; } = DateTime.UtcNow;
    public string Event { get; set; } = string.Empty;
    public string? Details { get; set; }
    public EventType EventType { get; set; }
    public SystemModule Module { get; set; }
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
}

public enum EventType
{
    Success = 0,
    Failure = 1,
    Error = 2,
    Info = 3
}

public enum SystemModule
{
    Auth = 0,
    Clients = 1,
    Cases = 2,
    Tasks = 3,
    Timesheets = 4,
    Billing = 5,
    Library = 6,
    Users = 7,
    Admin = 8,
    System = 9,
    Notifications = 10,
    UserManagement = 11
}
