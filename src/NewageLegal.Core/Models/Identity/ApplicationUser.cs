using Microsoft.AspNetCore.Identity;

namespace NewageLegal.Core.Models.Identity;

/// <summary>
/// Identity user in the tenant database. One per user per tenant.
/// The platform-level TenantUser record in the master DB points to this via ApplicationUserId.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    public string? JobTitle { get; set; }
    public string? Department { get; set; }
    public string? Initials { get; set; }
    public string? Phone { get; set; }

    // ── Billing config (LawFirm only — ignored if OrgType is not LawFirm) ─────
    public decimal DefaultChargeRate { get; set; } = 0m;
    public decimal WeeklyBudgetHours { get; set; } = 0m;
    public decimal WeeklyBudgetAmount { get; set; } = 0m;

    // ── Account state ─────────────────────────────────────────────────────────
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; } = false;
    public bool MustChangePassword { get; set; } = false;
    public DateTime? LastLoginAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string FullName => $"{FirstName} {LastName}".Trim();
}

/// <summary>
/// Identity role in the tenant database.
/// </summary>
public class ApplicationRole : IdentityRole<Guid>
{
    public string? Description { get; set; }
    public bool IsSystemRole { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
