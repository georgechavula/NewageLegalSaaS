using Microsoft.AspNetCore.Mvc.Rendering;
using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Core;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Invoices;

// ── List ──────────────────────────────────────────────────────────────────────
public class InvoiceListViewModel
{
    public Guid Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string CaseNumber { get; set; } = string.Empty;
    public string CaseTitle { get; set; } = string.Empty;
    public Guid CaseId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public Guid ClientId { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public InvoiceType InvoiceType { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public bool IsOverdue { get; set; }
}

// ── Detail ────────────────────────────────────────────────────────────────────
public class InvoiceDetailViewModel
{
    public Guid Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public Guid CaseId { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string CaseTitle { get; set; } = string.Empty;
    public Guid ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string? ClientAddress { get; set; }
    public string? ClientEmail { get; set; }
    public InvoiceType InvoiceType { get; set; }
    public InvoiceStatus Status { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? Notes { get; set; }
    public string? InternalNotes { get; set; }
    public decimal SubTotal { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string TaxLabel { get; set; } = "VAT";
    public decimal LevyRate { get; set; }
    public decimal LevyAmount { get; set; }
    public string LevyLabel { get; set; } = "Levy";
    public bool LevyEnabled { get; set; }
    public bool IsOverdue { get; set; }
    public DateTime? SentAt { get; set; }
    public string? VoidReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<InvoiceLineDetailViewModel> Lines { get; set; } = new();
    public List<PaymentViewModel> Payments { get; set; } = new();
}

public class InvoiceLineDetailViewModel
{
    public Guid Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public InvoiceLineType LineType { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal LineTotal { get; set; }
    public int SortOrder { get; set; }
    public DateOnly? TimesheetFromDate { get; set; }
    public DateOnly? TimesheetToDate { get; set; }
}

// ── Form ──────────────────────────────────────────────────────────────────────
public class InvoiceFormViewModel
{
    public Guid? Id { get; set; }

    [Required]
    [Display(Name = "Case")]
    public Guid CaseId { get; set; }

    [Required]
    [Display(Name = "Invoice Type")]
    public InvoiceType InvoiceType { get; set; } = InvoiceType.Hourly;

    [Required]
    [Display(Name = "Invoice Date")]
    public DateOnly InvoiceDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Due Date")]
    public DateOnly? DueDate { get; set; } =
        DateOnly.FromDateTime(DateTime.Today.AddDays(30));

    public string? Notes { get; set; }

    [Display(Name = "Internal Notes")]
    public string? InternalNotes { get; set; }

    [Display(Name = "Billing Amount")]
    public decimal? FixedBillingAmount { get; set; }

    public List<InvoiceServiceLineViewModel> ServiceLines { get; set; } = new();
    public List<Guid> DisbursementIds { get; set; } = new();

    // Dropdowns
    public List<SelectListItem> Cases { get; set; } = new();
    public InvoicePreviewViewModel? Preview { get; set; }
}

public class InvoiceServiceLineViewModel
{
    public Guid? ServiceId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; } = 0;
}

// ── Preview (AJAX) ────────────────────────────────────────────────────────────
public class InvoicePreviewViewModel
{
    public Guid CaseId { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string CaseTitle { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string ClientAddress { get; set; } = string.Empty;
    public BillingType BillingType { get; set; }
    public decimal? FixedContractAmount { get; set; }
    public decimal AlreadyBilled { get; set; }
    public decimal RemainingContract { get; set; }
    public List<TimesheetGroupViewModel> TimesheetGroups { get; set; } = new();
    public int TotalPendingMinutes { get; set; }
    public decimal TotalPendingValue { get; set; }
    public List<DisbursementPreviewViewModel> UnbilledDisbursements { get; set; } = new();
}

public class TimesheetGroupViewModel
{
    public Guid UserId { get; set; }
    public string GrinderName { get; set; } = string.Empty;
    public int TotalMinutes { get; set; }
    public decimal ChargeRate { get; set; }
    public decimal TotalValue { get; set; }
    public string TotalHours => $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
    public List<Guid> EntryIds { get; set; } = new();
}

public class DisbursementPreviewViewModel
{
    public Guid Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateOnly IncurredDate { get; set; }
    public decimal Amount { get; set; }
}

// ── Payments ──────────────────────────────────────────────────────────────────
public class PaymentViewModel
{
    public Guid Id { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public string RecordedBy { get; set; } = string.Empty;
}

public class RecordPaymentViewModel
{
    public Guid InvoiceId { get; set; }

    [Required]
    public DateOnly PaymentDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero.")]
    public decimal Amount { get; set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.BankTransfer;

    [MaxLength(200)]
    public string? Reference { get; set; }

    public string? Notes { get; set; }
}

public class PaymentListRow
{
    public Guid Id { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public Guid InvoiceId { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public Guid CaseId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public Guid ClientId { get; set; }
    public string RecordedBy { get; set; } = string.Empty;
}
