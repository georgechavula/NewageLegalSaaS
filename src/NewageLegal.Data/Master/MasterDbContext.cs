using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Master;

namespace NewageLegal.Data.Master;

/// <summary>
/// EF context for the master catalog database (NewageLegal_Master).
/// Holds: Tenants, TenantUsers, SubscriptionEvents.
/// Does NOT hold tenant-scoped data (Clients, Cases, etc.) —
/// that lives in each tenant's own application database.
/// </summary>
public class MasterDbContext : DbContext
{
    public MasterDbContext(DbContextOptions<MasterDbContext> options)
        : base(options)
    {
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantUser> TenantUsers => Set<TenantUser>();
    public DbSet<SubscriptionEvent> SubscriptionEvents => Set<SubscriptionEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Tenant>(e =>
        {
            e.ToTable("Tenants");
            e.HasIndex(t => t.Subdomain).IsUnique();
            e.HasIndex(t => t.Name);
            e.Property(t => t.Name).IsRequired().HasMaxLength(200);
            e.Property(t => t.Subdomain).IsRequired().HasMaxLength(50);
            e.Property(t => t.ConnectionString).IsRequired().HasMaxLength(1000);
        });

        modelBuilder.Entity<TenantUser>(e =>
        {
            e.ToTable("TenantUsers");
            e.HasIndex(u => u.Email).IsUnique();
            e.HasIndex(u => new { u.TenantId, u.Email });
            e.Property(u => u.Email).IsRequired().HasMaxLength(200);
            e.Property(u => u.FullName).IsRequired().HasMaxLength(200);

            e.HasOne(u => u.Tenant)
             .WithMany(t => t.Users)
             .HasForeignKey(u => u.TenantId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SubscriptionEvent>(e =>
        {
            e.ToTable("SubscriptionEvents");
            e.HasIndex(s => new { s.TenantId, s.OccurredAt });

            e.HasOne(s => s.Tenant)
             .WithMany(t => t.SubscriptionEvents)
             .HasForeignKey(s => s.TenantId)
             .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
