using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.Timesheets;

namespace NewageLegal.Core.Models.Billing;

public class Invoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string InvoiceNumber { get; set; } = string.Empty;
    public Guid CaseId { get; set; }
    public Guid ClientId { get; set; }
    public InvoiceType InvoiceType { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public decimal SubTotal { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public string Currency { get; set; } = "MWK";
    public string? Notes { get; set; }
    public string? InternalNotes { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? VoidedAt { get; set; }
    public Guid? VoidedByUserId { get; set; }
    public string? VoidReason { get; set; }
    public bool IsDeleted { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedByUserId { get; set; }

    // Navigation
    public Case Case { get; set; } = null!;
    public Client Client { get; set; } = null!;
    public ICollection<InvoiceLine> Lines { get; set; } = new List<InvoiceLine>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}

public enum InvoiceType { Hourly = 0, FixedPartial = 1, ServiceOnly = 2 }
public enum InvoiceStatus { Draft = 0, Sent = 1, PartiallyPaid = 2, Paid = 3, Voided = 4 }

// ─────────────────────────────────────────────────────────────────────────────

public class InvoiceLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceId { get; set; }
    public InvoiceLineType LineType { get; set; }
    public Guid? ServiceId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; } = 0;
    public decimal LineTotal { get; set; }
    public int SortOrder { get; set; }
    public DateOnly? TimesheetFromDate { get; set; }
    public DateOnly? TimesheetToDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Invoice Invoice { get; set; } = null!;
    public Service? Service { get; set; }
    public ICollection<InvoiceTimesheetLink> TimesheetLinks { get; set; } = new List<InvoiceTimesheetLink>();
}

public enum InvoiceLineType { TimesheetBatch = 0, FixedFee = 1, Service = 2, Disbursement = 3, Discount = 4 }

// ─────────────────────────────────────────────────────────────────────────────

public class InvoiceTimesheetLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceLineId { get; set; }
    public Guid TimesheetEntryId { get; set; }

    // Navigation
    public InvoiceLine InvoiceLine { get; set; } = null!;
    public TimesheetEntry TimesheetEntry { get; set; } = null!;
}

// ─────────────────────────────────────────────────────────────────────────────

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceId { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }

    // Navigation
    public Invoice Invoice { get; set; } = null!;
    public ApplicationUser CreatedBy { get; set; } = null!;
}

public enum PaymentMethod { BankTransfer = 0, Cash = 1, Cheque = 2, Card = 3, Other = 4 }

// ─────────────────────────────────────────────────────────────────────────────

public class Disbursement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Category { get; set; }
    public decimal Amount { get; set; }
    public DateOnly IncurredDate { get; set; }
    public string? ReceiptPath { get; set; }
    public string? Notes { get; set; }
    public bool IsBillable { get; set; } = true;
    public bool IsIncludedOnInvoice { get; set; } = false;
    public Guid? InvoiceLineId { get; set; }
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedByUserId { get; set; }

    // Navigation
    public Case Case { get; set; } = null!;
    public ApplicationUser CreatedBy { get; set; } = null!;
    public InvoiceLine? InvoiceLine { get; set; }
}

// ─────────────────────────────────────────────────────────────────────────────

public class Service
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal DefaultUnitPrice { get; set; }
    public string Unit { get; set; } = "Each";
    public bool TaxApplicable { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
