using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.Identity;

namespace NewageLegal.Core.Models.Timesheets;

public class TimesheetEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? CaseId { get; set; }
    public Guid UserId { get; set; }
    public Guid? TaskId { get; set; }
    public DateOnly WorkDate { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public int DurationMinutes { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal ChargeRateApplied { get; set; }
    public decimal GrossAmount { get; set; }
    public bool IsBillable { get; set; } = true;
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Pending;
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovalNotes { get; set; }
    public bool IsIncludedOnInvoice { get; set; } = false;
    public Guid? InvoiceId { get; set; }
    public int? ActivityId { get; set; }
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedByUserId { get; set; }

    // Navigation
    public Case? Case { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public ApplicationUser? ApprovedBy { get; set; }
    public Invoice? Invoice { get; set; }
    public TimesheetActivity? Activity { get; set; }
    public ICollection<InvoiceTimesheetLink> InvoiceLinks { get; set; } = new List<InvoiceTimesheetLink>();
}

public enum ApprovalStatus { Pending = 0, Approved = 1, Rejected = 2, Queried = 3 }
