using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Core.Models.Master;

/// <summary>
/// Platform-level user registration. One email = one TenantUser.
/// Each TenantUser belongs to exactly one tenant.
/// The actual authentication user (ApplicationUser) lives in the tenant's own database.
/// This master record allows us to route login attempts to the correct tenant DB.
/// </summary>
public class TenantUser
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    [Required, MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// The Id of the ApplicationUser record in the tenant's database.
    /// </summary>
    public Guid ApplicationUserId { get; set; }

    public bool IsTenantAdmin { get; set; } = false;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}
