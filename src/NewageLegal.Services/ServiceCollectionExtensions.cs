using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NewageLegal.Core.Abstractions;
using NewageLegal.Data.Master;
using NewageLegal.Services.Features;
using NewageLegal.Services.Tenancy;
using NewageLegal.Services.Provisioning;

namespace NewageLegal.Services;

/// <summary>
/// Groups all multi-tenancy wiring so Program.cs stays a one-liner.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers master DbContext, tenant context, feature resolver,
    /// and tenant DbContext factory.
    /// </summary>
    public static IServiceCollection AddNewageMultiTenancy(
        this IServiceCollection services,
        IConfiguration config)
    {
        // ── Options ───────────────────────────────────────────────────────────
        services.Configure<TenancyOptions>(config.GetSection("MultiTenancy"));

        // ── Master DB ─────────────────────────────────────────────────────────
        var masterConnection = config.GetConnectionString("MasterConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:MasterConnection is required.");

        services.AddDbContext<MasterDbContext>(opts =>
            opts.UseSqlServer(masterConnection));

        // ── Tenant context (one per request) ──────────────────────────────────
        services.AddScoped<ITenantContext, TenantContext>();

        // ── Feature resolver ──────────────────────────────────────────────────
        services.AddScoped<IFeatureResolver, FeatureResolver>();

        // ── Tenant DbContext factory (for building contexts per-request) ──────
        services.AddScoped<ITenantDbContextFactory, TenantDbContextFactory>();

        services.AddScoped<ITenantProvisioningService, TenantProvisioningService>();

        return services;
    }

    /// <summary>
    /// Registers the tenant resolution middleware in the pipeline.
    /// Place this after UseRouting() but before UseAuthentication().
    /// </summary>
    public static IApplicationBuilder UseTenantResolution(this IApplicationBuilder app)
    {
        return app.UseMiddleware<TenantResolutionMiddleware>();
    }
}
