using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Abstractions;
using NewageLegal.Data.TenantDb;

namespace NewageLegal.Services.Tenancy;

public interface ITenantDbContextFactory
{
    /// <summary>Create a TenantDbContext bound to the current tenant's database.</summary>
    TenantDbContext Create();

    /// <summary>Create a TenantDbContext for a specific connection string (used by provisioning).</summary>
    TenantDbContext Create(string connectionString);
}

/// <summary>
/// Factory that builds TenantDbContext using the connection string from ITenantContext.
/// Consumers that want per-request tenant DB access inject this instead of DbContext directly.
/// </summary>
public class TenantDbContextFactory : ITenantDbContextFactory
{
    private readonly ITenantContext _tenantContext;

    public TenantDbContextFactory(ITenantContext tenantContext)
    {
        _tenantContext = tenantContext;
    }

    public TenantDbContext Create()
    {
        if (!_tenantContext.IsResolved)
            throw new InvalidOperationException(
                "Cannot create tenant DbContext — no tenant has been resolved for this request.");

        return Create(_tenantContext.ConnectionString);
    }

    public TenantDbContext Create(string connectionString)
    {
        var options = new DbContextOptionsBuilder<TenantDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new TenantDbContext(options);
    }
}
