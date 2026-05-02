using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Users;

// ── List ──────────────────────────────────────────────────────────────────────
public class UserListViewModel
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Initials { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public string? Department { get; set; }
    public decimal DefaultChargeRate { get; set; }
    public bool IsActive { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<string> Roles { get; set; } = new();
}

// ── Create ────────────────────────────────────────────────────────────────────
public class CreateUserViewModel
{
    [Required, MaxLength(100)]
    [Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    [Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    [MaxLength(10)]
    public string Initials { get; set; } = string.Empty;

    [MaxLength(100)]
    [Display(Name = "Job Title")]
    public string? JobTitle { get; set; }

    [MaxLength(100)]
    public string? Department { get; set; }

    [MaxLength(20)]
    public string? Phone { get; set; }

    [Display(Name = "Default Charge Rate (per hour)")]
    [Range(0, double.MaxValue)]
    public decimal DefaultChargeRate { get; set; } = 0;

    [Required]
    [Display(Name = "Role")]
    public string Role { get; set; } = string.Empty;

    [Required, MinLength(8)]
    [Display(Name = "Temporary Password")]
    public string TemporaryPassword { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(TemporaryPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Display(Name = "Weekly Budget Hours")]
    [Range(0, 168)]
    public decimal WeeklyBudgetHours { get; set; } = 80;

    [Display(Name = "Weekly Budget Amount")]
    [Range(0, double.MaxValue)]
    public decimal WeeklyBudgetAmount { get; set; } = 0;

    public List<SelectListItem> AvailableRoles { get; set; } = new();
}

// ── Edit ──────────────────────────────────────────────────────────────────────
public class EditUserViewModel
{
    public Guid Id { get; set; }

    [Required, MaxLength(100)]
    [Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    [Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    [MaxLength(10)]
    public string Initials { get; set; } = string.Empty;

    [MaxLength(100)]
    [Display(Name = "Job Title")]
    public string? JobTitle { get; set; }

    [MaxLength(100)]
    public string? Department { get; set; }

    [MaxLength(20)]
    public string? Phone { get; set; }

    [Display(Name = "Default Charge Rate (per hour)")]
    [Range(0, double.MaxValue)]
    public decimal DefaultChargeRate { get; set; } = 0;

    [Required]
    [Display(Name = "Role")]
    public string Role { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    [Display(Name = "Weekly Budget Hours")]
    [Range(0, 168)]
    public decimal WeeklyBudgetHours { get; set; } = 80;

    [Display(Name = "Weekly Budget Amount")]
    [Range(0, double.MaxValue)]
    public decimal WeeklyBudgetAmount { get; set; } = 0;

    public List<SelectListItem> AvailableRoles { get; set; } = new();
}

// ── Detail ────────────────────────────────────────────────────────────────────
public class UserDetailViewModel
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Initials { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public string? Department { get; set; }
    public string? Phone { get; set; }
    public decimal DefaultChargeRate { get; set; }
    public decimal WeeklyBudgetHours { get; set; }
    public decimal WeeklyBudgetAmount { get; set; }
    public bool IsActive { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<string> Roles { get; set; } = new();

    // Activity
    public int TotalTimesheetEntries { get; set; }
    public int PendingTimesheetEntries { get; set; }
    public int ActiveCases { get; set; }
    public int OpenTasks { get; set; }
    public decimal TotalBilledHours { get; set; }
    public List<UserTimesheetSummary> TimesheetByCases { get; set; } = new();
}

public class UserTimesheetSummary
{
    public Guid CaseId { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public int TotalMinutes { get; set; }
    public decimal TotalValue { get; set; }
    public string TotalHours =>
        $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
}

// ── Reset Password ────────────────────────────────────────────────────────────
public class ResetPasswordViewModel
{
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;

    [Required, MinLength(8)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public bool MustChangeOnLogin { get; set; } = true;
}

// ── Change Own Password ───────────────────────────────────────────────────────
public class ChangePasswordViewModel
{
    [Required]
    [Display(Name = "Current Password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, MinLength(8)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm New Password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
