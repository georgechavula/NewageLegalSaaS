using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Disbursements;

public class DisbursementListViewModel
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string CaseTitle { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public DateOnly IncurredDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Category { get; set; }
    public decimal Amount { get; set; }
    public bool IsBillable { get; set; }
    public bool IsIncludedOnInvoice { get; set; }
    public string RecordedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class DisbursementFormViewModel
{
    public Guid? Id { get; set; }

    [Required]
    [Display(Name = "Case")]
    public Guid CaseId { get; set; }

    [Required]
    [Display(Name = "Date Incurred")]
    public DateOnly IncurredDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Required, MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? Category { get; set; }

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero.")]
    public decimal Amount { get; set; }

    [Display(Name = "Billable to Client")]
    public bool IsBillable { get; set; } = true;

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public List<SelectListItem> Cases { get; set; } = new();

    public static readonly List<string> Categories = new()
    {
        "Court Filing Fees",
        "Stamp Duty",
        "Postage & Courier",
        "Photocopying",
        "Travel & Accommodation",
        "Expert / Witness Fees",
        "Search Fees",
        "Registration Fees",
        "Telephone & Fax",
        "Miscellaneous"
    };
}
