using System.ComponentModel.DataAnnotations;
using NewageLegal.Core.Enums;

namespace NewageLegal.Core.Models.Master;

/// <summary>
/// Audit trail of subscription changes per tenant.
/// </summary>
public class SubscriptionEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    public SubscriptionEventType EventType { get; set; }
    public SubscriptionPlan? FromPlan { get; set; }
    public SubscriptionPlan? ToPlan { get; set; }
    public SubscriptionStatus? FromStatus { get; set; }
    public SubscriptionStatus? ToStatus { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;

    [MaxLength(200)]
    public string? TriggeredByEmail { get; set; }
}

public enum SubscriptionEventType
{
    TrialStarted = 0,
    TrialExpiring = 1,
    TrialExpired = 2,
    Subscribed = 3,
    PlanChanged = 4,
    Renewed = 5,
    Cancelled = 6,
    Suspended = 7,
    Reactivated = 8,
    Archived = 9
}
