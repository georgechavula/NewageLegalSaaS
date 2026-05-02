using NewageLegal.Core.Models.Core;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Clients;

// ── List ──────────────────────────────────────────────────────────────────────
public class ClientListViewModel
{
    public Guid Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string ClientType { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public int ActiveCaseCount { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

// ── Form (Create + Edit) ──────────────────────────────────────────────────────
public class ClientFormViewModel
{
    public Guid? Id { get; set; }

    public ClientType ClientType { get; set; } = ClientType.Individual;

    [MaxLength(100)]
    [Display(Name = "First Name")]
    public string? FirstName { get; set; }

    [MaxLength(100)]
    [Display(Name = "Last Name")]
    public string? LastName { get; set; }

    [MaxLength(300)]
    [Display(Name = "Company Name")]
    public string? CompanyName { get; set; }

    [MaxLength(100)]
    [Display(Name = "ID / Registration Number")]
    public string? RegistrationNumber { get; set; }

    [MaxLength(100)]
    [Display(Name = "Tax / VAT Number")]
    public string? TaxNumber { get; set; }

    [Required(ErrorMessage = "Email is required")]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(50)]
    [Display(Name = "Alternate Phone")]
    public string? AlternatePhone { get; set; }

    [MaxLength(500)]
    [Display(Name = "Physical Address")]
    public string? PhysicalAddress { get; set; }

    [MaxLength(500)]
    [Display(Name = "Postal Address")]
    public string? PostalAddress { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;
}

// ── Detail ────────────────────────────────────────────────────────────────────
public class ClientDetailViewModel
{
    public Guid Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public ClientType ClientType { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? TaxNumber { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? AlternatePhone { get; set; }
    public string? PhysicalAddress { get; set; }
    public string? PostalAddress { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<ClientContactViewModel> Contacts { get; set; } = new();
    public List<ClientCaseViewModel> Cases { get; set; } = new();
}

public class ClientContactViewModel
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Role { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public bool IsPrimary { get; set; }
}

public class ClientCaseViewModel
{
    public Guid Id { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusColor { get; set; } = string.Empty;
    public string BillingType { get; set; } = string.Empty;
    public DateOnly OpenedDate { get; set; }
}
