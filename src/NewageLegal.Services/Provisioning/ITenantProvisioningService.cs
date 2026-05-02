using NewageLegal.Core.Enums;

namespace NewageLegal.Services.Provisioning;

public interface ITenantProvisioningService
{
    Task<ProvisioningResult> ProvisionAsync(ProvisioningRequest request, CancellationToken ct = default);
    Task<bool> IsSubdomainAvailableAsync(string subdomain, CancellationToken ct = default);
}

public class ProvisioningRequest
{
    public string OrganisationName { get; set; } = string.Empty;
    public string Subdomain { get; set; } = string.Empty;
    public OrgType OrgType { get; set; }

    // Primary admin user
    public string AdminFirstName { get; set; } = string.Empty;
    public string AdminLastName { get; set; } = string.Empty;
    public string AdminEmail { get; set; } = string.Empty;
    public string AdminPassword { get; set; } = string.Empty;

    // Optional
    public string? Country { get; set; }
    public string? TimeZone { get; set; }
    public string? ContactPhone { get; set; }
}

public class ProvisioningResult
{
    public bool Success { get; set; }
    public Guid? TenantId { get; set; }
    public string? Subdomain { get; set; }
    public Guid? AdminUserId { get; set; }
    public List<string> Errors { get; set; } = new();

    public static ProvisioningResult Ok(Guid tenantId, string subdomain, Guid adminUserId) =>
        new() { Success = true, TenantId = tenantId, Subdomain = subdomain, AdminUserId = adminUserId };

    public static ProvisioningResult Fail(params string[] errors) =>
        new() { Success = false, Errors = errors.ToList() };
}
