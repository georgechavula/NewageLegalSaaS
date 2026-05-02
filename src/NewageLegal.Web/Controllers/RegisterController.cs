using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using NewageLegal.Core.Enums;
using NewageLegal.Services.Provisioning;
using NewageLegal.Services.Tenancy;

namespace NewageLegal.Web.Controllers;

/// <summary>
/// Public registration flow for new tenants.
/// Only accessible on the platform subdomain (e.g. register.newagelegal.local or newagelegal.local).
/// </summary>
[Route("Register")]
public class RegisterController : Controller
{
    private readonly ITenantProvisioningService _provisioning;
    private readonly TenancyOptions _options;
    private readonly ILogger<RegisterController> _logger;

    public RegisterController(
        ITenantProvisioningService provisioning,
        IOptions<TenancyOptions> options,
        ILogger<RegisterController> logger)
    {
        _provisioning = provisioning;
        _options = options.Value;
        _logger = logger;
    }

    [HttpGet("")]
    public IActionResult Index()
    {
        return View(new RegisterViewModel());
    }

    [HttpGet("CheckSubdomain")]
    public async Task<IActionResult> CheckSubdomain(string subdomain)
    {
        if (string.IsNullOrWhiteSpace(subdomain))
            return Json(new { available = false, reason = "empty" });

        var available = await _provisioning.IsSubdomainAvailableAsync(subdomain);
        return Json(new { available, subdomain });
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var request = new ProvisioningRequest
        {
            OrganisationName = model.OrganisationName,
            Subdomain = model.Subdomain,
            OrgType = model.OrgType,
            AdminFirstName = model.AdminFirstName,
            AdminLastName = model.AdminLastName,
            AdminEmail = model.AdminEmail,
            AdminPassword = model.AdminPassword,
            ContactPhone = model.ContactPhone,
            Country = model.Country,
            TimeZone = model.TimeZone
        };

        var result = await _provisioning.ProvisionAsync(request);
        if (!result.Success)
        {
            foreach (var err in result.Errors)
                ModelState.AddModelError(string.Empty, err);
            return View(model);
        }

        // Redirect to the new tenant's subdomain
        var tenantUrl = $"http://{result.Subdomain}.{_options.BaseDomain}";
        if (Request.Host.Port.HasValue && Request.Host.Port.Value != 80)
            tenantUrl += $":{Request.Host.Port.Value}";

        return View("Success", new RegistrationSuccessViewModel
        {
            OrganisationName = model.OrganisationName,
            Subdomain = result.Subdomain!,
            TenantUrl = tenantUrl,
            AdminEmail = model.AdminEmail
        });
    }
}

public class RegisterViewModel
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.MaxLength(200)]
    public string OrganisationName { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression(
        "^[a-z0-9]([a-z0-9-]{1,48}[a-z0-9])?$",
        ErrorMessage = "Subdomain must be lowercase letters, numbers or hyphens (3–50 chars).")]
    public string Subdomain { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    public OrgType OrgType { get; set; } = OrgType.LawFirm;

    [System.ComponentModel.DataAnnotations.Required]
    public string AdminFirstName { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    public string AdminLastName { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.EmailAddress]
    public string AdminEmail { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.MinLength(8)]
    [System.ComponentModel.DataAnnotations.DataType(
        System.ComponentModel.DataAnnotations.DataType.Password)]
    public string AdminPassword { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Compare(nameof(AdminPassword))]
    [System.ComponentModel.DataAnnotations.DataType(
        System.ComponentModel.DataAnnotations.DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    public string? ContactPhone { get; set; }
    public string? Country { get; set; } = "Malawi";
    public string? TimeZone { get; set; } = "Africa/Blantyre";

    [System.ComponentModel.DataAnnotations.Range(
        typeof(bool), "true", "true",
        ErrorMessage = "You must accept the terms and conditions.")]
    public bool AcceptTerms { get; set; }
}

public class RegistrationSuccessViewModel
{
    public string OrganisationName { get; set; } = string.Empty;
    public string Subdomain { get; set; } = string.Empty;
    public string TenantUrl { get; set; } = string.Empty;
    public string AdminEmail { get; set; } = string.Empty;
}
