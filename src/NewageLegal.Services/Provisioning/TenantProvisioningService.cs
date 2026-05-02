using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewageLegal.Core.Enums;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.Master;
using NewageLegal.Data.Master;
using NewageLegal.Data.TenantDb;
using NewageLegal.Services.Tenancy;
using System.Text.RegularExpressions;

namespace NewageLegal.Services.Provisioning;

public class TenantProvisioningService : ITenantProvisioningService
{
    private readonly MasterDbContext _master;
    private readonly ITenantDbContextFactory _tenantFactory;
    private readonly IConfiguration _config;
    private readonly TenancyOptions _options;
    private readonly ILogger<TenantProvisioningService> _logger;

    public TenantProvisioningService(
        MasterDbContext master,
        ITenantDbContextFactory tenantFactory,
        IConfiguration config,
        IOptions<TenancyOptions> options,
        ILogger<TenantProvisioningService> logger)
    {
        _master = master;
        _tenantFactory = tenantFactory;
        _config = config;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<bool> IsSubdomainAvailableAsync(string subdomain, CancellationToken ct = default)
    {
        subdomain = subdomain.Trim().ToLowerInvariant();

        if (!IsValidSubdomainFormat(subdomain)) return false;
        if (_options.ReservedSubdomains.Contains(subdomain, StringComparer.OrdinalIgnoreCase))
            return false;

        var exists = await _master.Tenants
            .AsNoTracking()
            .AnyAsync(t => t.Subdomain == subdomain, ct);

        return !exists;
    }

    public async Task<ProvisioningResult> ProvisionAsync(ProvisioningRequest req, CancellationToken ct = default)
    {
        // ── Validate ─────────────────────────────────────────────────────────
        var errors = ValidateRequest(req);
        if (errors.Count > 0) return ProvisioningResult.Fail(errors.ToArray());

        var subdomain = req.Subdomain.Trim().ToLowerInvariant();
        if (!await IsSubdomainAvailableAsync(subdomain, ct))
            return ProvisioningResult.Fail($"Subdomain '{subdomain}' is not available.");

        // ── Build connection string for the new tenant DB ────────────────────
        var template = _config.GetConnectionString("TenantTemplate")
            ?? throw new InvalidOperationException("ConnectionStrings:TenantTemplate missing.");
        var dbName = $"{_options.TenantDatabasePrefix}{subdomain}";
        var tenantConnectionString = template.Replace("{DATABASE_NAME}", dbName);

        // ── Create master tenant record (not yet provisioned) ────────────────
        var tenant = new Tenant
        {
            Name = req.OrganisationName.Trim(),
            Subdomain = subdomain,
            OrgType = req.OrgType,
            ConnectionString = tenantConnectionString,
            Plan = SubscriptionPlan.Trial,
            Status = SubscriptionStatus.Trial,
            TrialStartedAt = DateTime.UtcNow,
            TrialEndsAt = DateTime.UtcNow.AddDays(_options.TrialDurationDays),
            PrimaryContactName = $"{req.AdminFirstName} {req.AdminLastName}".Trim(),
            PrimaryContactEmail = req.AdminEmail.Trim().ToLowerInvariant(),
            PrimaryContactPhone = req.ContactPhone,
            Country = req.Country,
            TimeZone = req.TimeZone,
            IsActive = true,
            IsProvisioned = false
        };

        _master.Tenants.Add(tenant);
        _master.SubscriptionEvents.Add(new SubscriptionEvent
        {
            Tenant = tenant,
            EventType = SubscriptionEventType.TrialStarted,
            ToPlan = SubscriptionPlan.Trial,
            ToStatus = SubscriptionStatus.Trial,
            TriggeredByEmail = req.AdminEmail,
            Notes = $"New tenant registration — {req.OrgType} — {_options.TrialDurationDays}-day trial."
        });
        await _master.SaveChangesAsync(ct);

        // ── Create the tenant database ───────────────────────────────────────
        try
        {
            using var db = _tenantFactory.Create(tenantConnectionString);
            _logger.LogInformation("Creating tenant database {DbName}…", dbName);
            await db.Database.EnsureCreatedAsync(ct);
            _logger.LogInformation("Tenant database {DbName} created.", dbName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create database for tenant {Subdomain}", subdomain);
            _master.Tenants.Remove(tenant);
            await _master.SaveChangesAsync(ct);
            return ProvisioningResult.Fail("Database creation failed. Please try again or contact support.");
        }

        // ── Seed default data and admin user ─────────────────────────────────
        Guid adminUserId;
        try
        {
            adminUserId = await SeedDefaultsAsync(tenant, req, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to seed tenant {Subdomain}", subdomain);
            return ProvisioningResult.Fail("Account setup failed. Please contact support.");
        }

        // ── Register platform-level TenantUser ───────────────────────────────
        _master.TenantUsers.Add(new TenantUser
        {
            TenantId = tenant.Id,
            Email = req.AdminEmail.Trim().ToLowerInvariant(),
            FullName = $"{req.AdminFirstName} {req.AdminLastName}".Trim(),
            ApplicationUserId = adminUserId,
            IsTenantAdmin = true,
            IsActive = true
        });

        // ── Mark tenant provisioned ──────────────────────────────────────────
        tenant.IsProvisioned = true;
        tenant.ProvisionedAt = DateTime.UtcNow;
        await _master.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Tenant {Name} ({Subdomain}) provisioned successfully as {OrgType}.",
            tenant.Name, tenant.Subdomain, tenant.OrgType);

        return ProvisioningResult.Ok(tenant.Id, tenant.Subdomain, adminUserId);
    }

    private async Task<Guid> SeedDefaultsAsync(Tenant tenant, ProvisioningRequest req, CancellationToken ct)
    {
        using var db = _tenantFactory.Create(tenant.ConnectionString);

        // Create the admin user via Identity's password hasher
        var hasher = new PasswordHasher<ApplicationUser>();
        var admin = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = req.AdminEmail.Trim().ToLowerInvariant(),
            NormalizedUserName = req.AdminEmail.Trim().ToUpperInvariant(),
            Email = req.AdminEmail.Trim().ToLowerInvariant(),
            NormalizedEmail = req.AdminEmail.Trim().ToUpperInvariant(),
            EmailConfirmed = true,
            FirstName = req.AdminFirstName.Trim(),
            LastName = req.AdminLastName.Trim(),
            Initials = GetInitials(req.AdminFirstName, req.AdminLastName),
            JobTitle = "Administrator",
            IsActive = true,
            MustChangePassword = false,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        admin.PasswordHash = hasher.HashPassword(admin, req.AdminPassword);

        // Create roles appropriate to OrgType
        var roles = GetRolesForOrgType(tenant.OrgType);
        foreach (var roleName in roles)
        {
            db.Roles.Add(new ApplicationRole
            {
                Id = Guid.NewGuid(),
                Name = roleName,
                NormalizedName = roleName.ToUpperInvariant(),
                Description = GetRoleDescription(roleName),
                IsSystemRole = true,
                ConcurrencyStamp = Guid.NewGuid().ToString()
            });
        }

        db.Users.Add(admin);
        await db.SaveChangesAsync(ct);

        // Assign admin to SuperAdmin role
        var superAdminRole = await db.Roles
            .FirstAsync(r => r.Name == "SuperAdmin", ct);

        db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>
        {
            UserId = admin.Id,
            RoleId = superAdminRole.Id
        });
        await db.SaveChangesAsync(ct);

        await TenantLookupSeeder.SeedAsync(db);

        return admin.Id;
    }

    private static string GetInitials(string first, string last)
    {
        var f = string.IsNullOrWhiteSpace(first) ? "" : first.Trim()[0].ToString().ToUpperInvariant();
        var l = string.IsNullOrWhiteSpace(last) ? "" : last.Trim()[0].ToString().ToUpperInvariant();
        return f + l;
    }

    private static string[] GetRolesForOrgType(OrgType orgType) => orgType switch
    {
        OrgType.LawFirm => new[]
        {
            "SuperAdmin", "Partner", "Manager", "Associate", "Secretary", "Accounts", "Grinder"
        },
        OrgType.CorporateLegal => new[]
        {
            "SuperAdmin", "Head of Legal", "Legal Counsel", "Paralegal", "Assistant"
        },
        OrgType.LegalAidNGO => new[]
        {
            "SuperAdmin", "Director", "Lawyer", "Paralegal", "DataEntry", "Volunteer"
        },
        _ => new[] { "SuperAdmin" }
    };

    private static string GetRoleDescription(string roleName) => roleName switch
    {
        "SuperAdmin" => "Full system access. Can manage users, settings, and all data.",
        "Partner" => "Senior attorney with broad access to cases and billing.",
        "Manager" => "Oversees operations and staff performance.",
        "Associate" => "Attorney with case management access.",
        "Secretary" => "Administrative support for attorneys.",
        "Accounts" => "Billing, invoicing, and payment management.",
        "Grinder" => "Billable-hours attorney tracked for utilisation.",
        "Head of Legal" => "Leads the in-house legal team.",
        "Legal Counsel" => "In-house attorney handling company matters.",
        "Paralegal" => "Legal support staff.",
        "Assistant" => "Administrative support.",
        "Director" => "Organisation leader with full oversight.",
        "Lawyer" => "Qualified legal practitioner.",
        "DataEntry" => "Limited to entering new clients and documents.",
        "Volunteer" => "Read-only access to assigned cases.",
        _ => ""
    };

    private static List<string> ValidateRequest(ProvisioningRequest req)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(req.OrganisationName))
            errors.Add("Organisation name is required.");
        if (string.IsNullOrWhiteSpace(req.Subdomain))
            errors.Add("Subdomain is required.");
        else if (!IsValidSubdomainFormat(req.Subdomain.Trim().ToLowerInvariant()))
            errors.Add("Subdomain can only contain lowercase letters, numbers, and hyphens (3–50 chars).");

        if (string.IsNullOrWhiteSpace(req.AdminFirstName)) errors.Add("Admin first name is required.");
        if (string.IsNullOrWhiteSpace(req.AdminLastName))  errors.Add("Admin last name is required.");
        if (string.IsNullOrWhiteSpace(req.AdminEmail))     errors.Add("Admin email is required.");
        else if (!IsValidEmail(req.AdminEmail))            errors.Add("Admin email is not valid.");
        if (string.IsNullOrWhiteSpace(req.AdminPassword) || req.AdminPassword.Length < 8)
            errors.Add("Admin password must be at least 8 characters.");

        return errors;
    }

    private static bool IsValidSubdomainFormat(string sub) =>
        !string.IsNullOrWhiteSpace(sub)
        && Regex.IsMatch(sub, @"^[a-z0-9]([a-z0-9-]{1,48}[a-z0-9])?$");

    private static bool IsValidEmail(string email)
    {
        try { _ = new System.Net.Mail.MailAddress(email); return true; }
        catch { return false; }
    }
}
