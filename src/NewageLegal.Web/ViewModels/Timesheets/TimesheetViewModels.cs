using Microsoft.AspNetCore.Mvc.Rendering;
using NewageLegal.Core.Models.Timesheets;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Timesheets;

// ── List ──────────────────────────────────────────────────────────────────────
public class TimesheetListViewModel
{
    public Guid Id { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string CaseTitle { get; set; } = string.Empty;
    public Guid? CaseId { get; set; }
    public string GrinderName { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int DurationMinutes { get; set; }
    public string Duration => $"{DurationMinutes / 60}h {DurationMinutes % 60}m";
    public string Description { get; set; } = string.Empty;
    public decimal ChargeRateApplied { get; set; }
    public decimal GrossAmount { get; set; }
    public bool IsBillable { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; }
    public string ApprovalStatusLabel => ApprovalStatus.ToString();
    public bool IsIncludedOnInvoice { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ActivityName { get; set; }
}

// ── Form (Create + Edit) ──────────────────────────────────────────────────────
public class TimesheetFormViewModel
{
    public Guid? Id { get; set; }

    [Display(Name = "Case")]
    public Guid? CaseId { get; set; }

    [Display(Name = "Task")]
    public Guid? TaskId { get; set; }

    [Display(Name = "Admin Time")]
    public bool IsAdminTime { get; set; } = false;

    [Required]
    [Display(Name = "Work Date")]
    public DateOnly WorkDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Start Time")]
    public TimeOnly? StartTime { get; set; }

    [Display(Name = "End Time")]
    public TimeOnly? EndTime { get; set; }

    [Required]
    [Range(1, 9999)]
    [Display(Name = "Duration (minutes)")]
    public int DurationMinutes { get; set; }

    [Required, MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Billable")]
    public bool IsBillable { get; set; } = true;

    [Display(Name = "Charge Rate")]
    public decimal ChargeRateApplied { get; set; }

    [Required(ErrorMessage = "Please select an activity.")]
    [Display(Name = "Activity")]
    public int ActivityId { get; set; }

    // Dropdowns
    public List<SelectListItem> Cases { get; set; } = new();
    public List<SelectListItem> Tasks { get; set; } = new();
    public List<SelectListItem> AdminTasks { get; set; } = new();
    public List<SelectListItem> Activities { get; set; } = new();
}

// ── Summary ───────────────────────────────────────────────────────────────────
public class TimesheetSummaryViewModel
{
    public Guid CaseId { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string CaseTitle { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string BillingType { get; set; } = string.Empty;
    public int TotalMinutes { get; set; }
    public int PendingMinutes { get; set; }
    public int ApprovedMinutes { get; set; }
    public int BilledMinutes { get; set; }
    public decimal TotalValue { get; set; }
    public decimal ApprovedValue { get; set; }
    public string TotalTime => $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
    public string ApprovedTime => $"{ApprovedMinutes / 60}h {ApprovedMinutes % 60}m";
    public int EntryCount { get; set; }
    public int PendingCount { get; set; }
}
