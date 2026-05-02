using System.ComponentModel.DataAnnotations;
using NewageLegal.Core.Enums;

namespace NewageLegal.Core.Models.Master;

/// <summary>
/// Represents a tenant organisation in the master catalog database.
/// Each tenant has its own application database named NewageLegal_{Subdomain}.
/// </summary>
public class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Unique URL-safe identifier used for both subdomain routing
    /// and the tenant's database name (NewageLegal_{Subdomain}).
    /// Lowercase letters, digits, and hyphens only.
    /// </summary>
    [Required, MaxLength(50)]
    public string Subdomain { get; set; } = string.Empty;

    public OrgType OrgType { get; set; } = OrgType.LawFirm;

    /// <summary>
    /// Full connection string to this tenant's application database.
    /// Built from template at provisioning time and stored here for fast lookup.
    /// </summary>
    [Required, MaxLength(1000)]
    public string ConnectionString { get; set; } = string.Empty;

    // ── Subscription ──────────────────────────────────────────────────────────
    public SubscriptionPlan Plan { get; set; } = SubscriptionPlan.Trial;
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Trial;

    public DateTime TrialStartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? TrialEndsAt { get; set; }
    public DateTime? SubscribedUntil { get; set; }

    // ── Contact ───────────────────────────────────────────────────────────────
    [MaxLength(200)]
    public string? PrimaryContactName { get; set; }

    [MaxLength(200)]
    public string? PrimaryContactEmail { get; set; }

    [MaxLength(50)]
    public string? PrimaryContactPhone { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; }

    [MaxLength(100)]
    public string? TimeZone { get; set; }

    // ── Status flags ──────────────────────────────────────────────────────────
    public bool IsActive { get; set; } = true;
    public bool IsProvisioned { get; set; } = false;
    public DateTime? ProvisionedAt { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public string? SuspensionReason { get; set; }

    // ── Audit ─────────────────────────────────────────────────────────────────
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // ── Navigation ────────────────────────────────────────────────────────────
    public List<TenantUser> Users { get; set; } = new();
    public List<SubscriptionEvent> SubscriptionEvents { get; set; } = new();

    // ── Computed ──────────────────────────────────────────────────────────────
    public bool IsInTrial => Status == SubscriptionStatus.Trial;
    public bool IsTrialExpired => TrialEndsAt.HasValue && TrialEndsAt.Value < DateTime.UtcNow;
    public int TrialDaysRemaining =>
        TrialEndsAt.HasValue
            ? Math.Max(0, (int)(TrialEndsAt.Value - DateTime.UtcNow).TotalDays)
            : 0;
}
