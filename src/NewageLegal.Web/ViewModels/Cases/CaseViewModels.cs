using Microsoft.AspNetCore.Mvc.Rendering;
using NewageLegal.Core.Models.Core;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Cases;

// ── List ──────────────────────────────────────────────────────────────────────
public class CaseListViewModel
{
    public Guid Id { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public Guid ClientId { get; set; }
    public string PracticeArea { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusColor { get; set; } = string.Empty;
    public string BillingType { get; set; } = string.Empty;
    public DateOnly OpenedDate { get; set; }
    public int TeamMemberCount { get; set; }
    public int OpenTaskCount { get; set; }
    public bool IsConfidential { get; set; }
}

// ── Form (Create + Edit) ──────────────────────────────────────────────────────
public class CaseFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Title is required")]
    [MaxLength(500)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    [Required(ErrorMessage = "Please select a client")]
    [Display(Name = "Client")]
    public Guid ClientId { get; set; }

    [Required(ErrorMessage = "Please select a practice area")]
    [Display(Name = "Practice Area")]
    public int PracticeAreaId { get; set; }

    [Required(ErrorMessage = "Please select a status")]
    [Display(Name = "Case Status")]
    public int CaseStatusId { get; set; }

    [Display(Name = "Billing Type")]
    public BillingType BillingType { get; set; } = BillingType.Hourly;

    [Display(Name = "Fixed Contract Amount")]
    public decimal? FixedContractAmount { get; set; }

    public string? ContractCurrency { get; set; }

    [Required]
    [Display(Name = "Opened Date")]
    public DateOnly OpenedDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Court Reference")]
    public string? CourtReference { get; set; }

    [Display(Name = "Opposing Party")]
    public string? OpposingParty { get; set; }

    [Display(Name = "Opposing Counsel")]
    public string? OpposingCounsel { get; set; }

    [Display(Name = "Confidential Case")]
    public bool IsConfidential { get; set; } = false;

    public string? Notes { get; set; }

    // Dropdowns
    public List<SelectListItem> Clients { get; set; } = new();
    public List<SelectListItem> PracticeAreas { get; set; } = new();
    public List<SelectListItem> CaseStatuses { get; set; } = new();
}

// ── Detail ────────────────────────────────────────────────────────────────────
public class CaseDetailViewModel
{
    public Guid Id { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string PracticeArea { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusColor { get; set; } = string.Empty;
    public BillingType BillingType { get; set; }
    public decimal? FixedContractAmount { get; set; }
    public string? ContractCurrency { get; set; }
    public DateOnly OpenedDate { get; set; }
    public DateOnly? ClosedDate { get; set; }
    public string? CourtReference { get; set; }
    public string? OpposingParty { get; set; }
    public string? OpposingCounsel { get; set; }
    public bool IsConfidential { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<CaseTeamMemberViewModel> TeamMembers { get; set; } = new();
    public List<CaseTaskViewModel> RecentTasks { get; set; } = new();
    public List<CaseTimesheetSummaryViewModel> TimesheetSummary { get; set; } = new();
    public CaseFinancialSummaryViewModel Financial { get; set; } = new();
    public List<CaseDisbursementSummaryViewModel> Disbursements { get; set; } = new();
    public decimal TotalDisbursements { get; set; }
    public decimal UnbilledDisbursements { get; set; }
}

// ── Supporting view models ────────────────────────────────────────────────────
public class CaseTeamMemberViewModel
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Initials { get; set; } = string.Empty;
    public string CaseRole { get; set; } = string.Empty;
    public decimal EffectiveChargeRate { get; set; }
    public bool CanApproveTime { get; set; }
    public bool IsActive { get; set; }
}

public class CaseTaskViewModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusColor { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string PriorityColor { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public bool IsOverdue { get; set; }
}

public class CaseTimesheetSummaryViewModel
{
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public int TotalMinutes { get; set; }
    public int ApprovedMinutes { get; set; }
    public int BilledMinutes { get; set; }
    public decimal TotalAmount { get; set; }
    public string TotalHours => $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
    public string ApprovedHours => $"{ApprovedMinutes / 60}h {ApprovedMinutes % 60}m";
    public string BilledHours => $"{BilledMinutes / 60}h {BilledMinutes % 60}m";
}

public class CaseFinancialSummaryViewModel
{
    public decimal TotalTimeValue { get; set; }
    public decimal ApprovedTimeValue { get; set; }
    public decimal BilledAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public decimal? FixedContractAmount { get; set; }
}

public class CaseDisbursementSummaryViewModel
{
    public Guid Id { get; set; }
    public DateOnly IncurredDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Category { get; set; }
    public decimal Amount { get; set; }
    public bool IsBillable { get; set; }
    public bool IsIncludedOnInvoice { get; set; }
}

// ── Add Team Member ───────────────────────────────────────────────────────────
public class AddTeamMemberViewModel
{
    public Guid CaseId { get; set; }
    public Guid UserId { get; set; }
    public CaseRole CaseRole { get; set; } = CaseRole.Associate;
    public decimal? ChargeRateOverride { get; set; }
    public bool CanApproveTime { get; set; } = false;
    public List<SelectListItem> Users { get; set; } = new();
}
