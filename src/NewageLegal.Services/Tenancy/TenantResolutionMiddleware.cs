using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NewageLegal.Core.Abstractions;
using NewageLegal.Data.Master;

namespace NewageLegal.Services.Tenancy;

/// <summary>
/// Resolves the tenant from the request's subdomain and populates ITenantContext.
/// Runs early in the pipeline, after routing but before authentication.
///
/// Routing rules:
///   - newagelegal.local          → marketing site, no tenant
///   - www.newagelegal.local      → marketing site, no tenant
///   - app.newagelegal.local      → tenant picker / platform login, no tenant
///   - admin.newagelegal.local    → platform super-admin, no tenant
///   - register.newagelegal.local → public registration, no tenant
///   - {sub}.newagelegal.local    → tenant app — resolve tenant from {sub}
/// </summary>
public class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantResolutionMiddleware> _logger;
    private readonly TenancyOptions _options;

    public TenantResolutionMiddleware(
        RequestDelegate next,
        ILogger<TenantResolutionMiddleware> logger,
        IConfiguration config)
    {
        _next = next;
        _logger = logger;
        _options = new TenancyOptions();
        config.GetSection("MultiTenancy").Bind(_options);
    }

    public async Task InvokeAsync(
        HttpContext context,
        ITenantContext tenantContext,
        MasterDbContext masterDb)
    {
        var subdomain = ExtractSubdomain(context.Request.Host.Host);

        if (IsReservedOrEmpty(subdomain))
        {
            // Marketing / app / admin / register — no tenant resolution needed
            context.Items["IsPlatformRoute"] = true;
            await _next(context);
            return;
        }

        var tenant = await masterDb.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Subdomain == subdomain && t.IsActive);

        if (tenant == null)
        {
            _logger.LogWarning("No active tenant found for subdomain '{Subdomain}'", subdomain);
            context.Response.StatusCode = 404;
            await context.Response.WriteAsync("Organisation not found.");
            return;
        }

        if (!tenant.IsProvisioned)
        {
            _logger.LogWarning("Tenant '{Subdomain}' not yet provisioned", subdomain);
            context.Response.StatusCode = 503;
            await context.Response.WriteAsync("Your account is being set up. Please try again in a moment.");
            return;
        }

        var info = new TenantContextInfo(
            TenantId: tenant.Id,
            TenantName: tenant.Name,
            Subdomain: tenant.Subdomain,
            OrgType: tenant.OrgType,
            ConnectionString: tenant.ConnectionString,
            IsInTrial: tenant.IsInTrial,
            IsTrialExpired: tenant.IsTrialExpired,
            TrialDaysRemaining: tenant.TrialDaysRemaining,
            SubscriptionStatus: tenant.Status
        );

        tenantContext.SetTenant(info);

        _logger.LogDebug(
            "Resolved tenant '{Name}' ({Subdomain}) of type {OrgType}",
            tenant.Name, tenant.Subdomain, tenant.OrgType);

        await _next(context);
    }

    private string ExtractSubdomain(string host)
    {
        // Strip port
        var hostOnly = host.Split(':')[0].ToLowerInvariant();

        // Localhost / IP → no subdomain
        if (hostOnly == "localhost" || System.Net.IPAddress.TryParse(hostOnly, out _))
            return string.Empty;

        // Expect {sub}.newagelegal.local — split on dots, first segment is subdomain
        var parts = hostOnly.Split('.');
        if (parts.Length < 3) return string.Empty;   // e.g. "newagelegal.local" → no subdomain

        return parts[0];
    }

    private bool IsReservedOrEmpty(string subdomain)
    {
        if (string.IsNullOrWhiteSpace(subdomain)) return true;
        if (_options.ReservedSubdomains.Contains(subdomain, StringComparer.OrdinalIgnoreCase))
            return true;
        return false;
    }
}

/// <summary>
/// Bound from appsettings.json → MultiTenancy section.
/// </summary>
public class TenancyOptions
{
    public string BaseDomain { get; set; } = "newagelegal.local";
    public string MarketingSubdomain { get; set; } = "www";
    public string AppSubdomain { get; set; } = "app";
    public string AdminSubdomain { get; set; } = "admin";
    public List<string> ReservedSubdomains { get; set; } = new();
    public string TenantDatabasePrefix { get; set; } = "NewageLegal_";
    public int TrialDurationDays { get; set; } = 14;
}
