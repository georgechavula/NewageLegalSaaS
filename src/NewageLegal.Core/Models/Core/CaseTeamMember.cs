using NewageLegal.Core.Models.Identity;

namespace NewageLegal.Core.Models.Core;

public class CaseTeamMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public Guid UserId { get; set; }
    public CaseRole CaseRole { get; set; }
    public decimal? ChargeRateOverride { get; set; }
    public decimal EffectiveChargeRate { get; set; }
    public bool CanApproveTime { get; set; } = false;
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public Guid AssignedByUserId { get; set; }
    public DateTime? RemovedAt { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation
    public Case Case { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}

public enum CaseRole { Partner = 0, Associate = 1, Paralegal = 2, Support = 3 }
