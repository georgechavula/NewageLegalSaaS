using Microsoft.AspNetCore.Mvc.Rendering;
using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.Tasks;
using System.ComponentModel.DataAnnotations;
using TaskPriority = NewageLegal.Core.Models.Tasks.TaskPriority;
using TaskStatus = NewageLegal.Core.Models.Tasks.TaskStatus;

namespace NewageLegal.Web.ViewModels.Settings;

// ── Main index view model ─────────────────────────────────────────────────────
public class SettingsIndexViewModel
{
    public string ActiveTab { get; set; } = "firm";
    public FirmSettingsViewModel FirmSettings { get; set; } = new();
    public List<PracticeArea> PracticeAreas { get; set; } = new();
    public List<CaseStatus> CaseStatuses { get; set; } = new();
    public List<TaskStatus> TaskStatuses { get; set; } = new();
    public List<TaskPriority> TaskPriorities { get; set; } = new();
    public List<Service> Services { get; set; } = new();
    public List<TimesheetActivity> TimesheetActivities { get; set; } = new();
}

// ── Firm Settings ─────────────────────────────────────────────────────────────
public class FirmSettingsViewModel
{
    [Required, MaxLength(200)]
    [Display(Name = "Organisation Name")]
    public string FirmName { get; set; } = string.Empty;

    [MaxLength(5)]
    [Display(Name = "Default Currency")]
    public string DefaultCurrency { get; set; } = "MWK";

    [MaxLength(50)]
    [Display(Name = "Tax Label")]
    public string TaxLabel { get; set; } = "VAT";

    [Range(0, 100)]
    [Display(Name = "Tax Rate (%)")]
    public decimal TaxRate { get; set; } = 0;

    [MaxLength(50)]
    [Display(Name = "Levy Label")]
    public string LevyLabel { get; set; } = "MLS Levy";

    [Range(0, 100)]
    [Display(Name = "Levy Rate (%)")]
    public decimal LevyRate { get; set; } = 0;

    [Display(Name = "Levy Enabled")]
    public bool LevyEnabled { get; set; } = false;

    [MaxLength(20)]
    [Display(Name = "Invoice Prefix")]
    public string InvoicePrefix { get; set; } = "INV-";

    [Display(Name = "Invoice Next Number")]
    public int InvoiceNextNumber { get; set; } = 1;

    [Display(Name = "Time Zone")]
    public string TimeZone { get; set; } = "Africa/Blantyre";

    [Display(Name = "Billing Enabled")]
    public bool BillingEnabled { get; set; } = true;

    [MaxLength(10)]
    [Display(Name = "Primary Color")]
    public string? PrimaryColor { get; set; }

    public List<SelectListItem> AvailableCurrencies { get; set; } = new();
}

// ── Practice Area ─────────────────────────────────────────────────────────────
public class PracticeAreaViewModel
{
    public int Id { get; set; }
    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

// ── Case Status ───────────────────────────────────────────────────────────────
public class CaseStatusViewModel
{
    public int Id { get; set; }
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(10)]
    public string ColorHex { get; set; } = "#6c757d";
    public bool IsDefault { get; set; } = false;
    public int SortOrder { get; set; }
}

// ── Task Status ───────────────────────────────────────────────────────────────
public class TaskStatusViewModel
{
    public int Id { get; set; }
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(10)]
    public string ColorHex { get; set; } = "#6c757d";
    public int SortOrder { get; set; }
    public bool IsCompletedState { get; set; } = false;
}

// ── Task Priority ─────────────────────────────────────────────────────────────
public class TaskPriorityViewModel
{
    public int Id { get; set; }
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(10)]
    public string ColorHex { get; set; } = "#6c757d";
    public int SortOrder { get; set; }
}

// ── Service ───────────────────────────────────────────────────────────────────
public class ServiceViewModel
{
    public Guid Id { get; set; }
    [Required, MaxLength(20)]
    public string Code { get; set; } = string.Empty;
    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    [Range(0, double.MaxValue)]
    public decimal DefaultUnitPrice { get; set; }
    [MaxLength(50)]
    public string Unit { get; set; } = "Each";
    public bool TaxApplicable { get; set; } = true;
    public bool IsActive { get; set; } = true;
}
