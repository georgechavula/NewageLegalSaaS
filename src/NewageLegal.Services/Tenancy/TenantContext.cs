using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;

namespace NewageLegal.Services.Tenancy;

/// <summary>
/// Default implementation of ITenantContext. Registered as Scoped — one per request.
/// Populated by TenantResolutionMiddleware.
/// </summary>
public class TenantContext : ITenantContext
{
    private TenantContextInfo? _info;

    public bool IsResolved => _info != null;

    public Guid TenantId =>
        _info?.TenantId ?? throw new InvalidOperationException("Tenant has not been resolved for this request.");

    public string TenantName =>
        _info?.TenantName ?? throw new InvalidOperationException("Tenant has not been resolved for this request.");

    public string Subdomain =>
        _info?.Subdomain ?? throw new InvalidOperationException("Tenant has not been resolved for this request.");

    public OrgType OrgType =>
        _info?.OrgType ?? throw new InvalidOperationException("Tenant has not been resolved for this request.");

    public string ConnectionString =>
        _info?.ConnectionString ?? throw new InvalidOperationException("Tenant has not been resolved for this request.");

    public bool IsInTrial => _info?.IsInTrial ?? false;
    public bool IsTrialExpired => _info?.IsTrialExpired ?? false;
    public int TrialDaysRemaining => _info?.TrialDaysRemaining ?? 0;

    public SubscriptionStatus SubscriptionStatus =>
        _info?.SubscriptionStatus ?? SubscriptionStatus.Archived;

    public void SetTenant(TenantContextInfo tenant)
    {
        if (_info != null)
            throw new InvalidOperationException("Tenant has already been resolved for this request.");

        _info = tenant ?? throw new ArgumentNullException(nameof(tenant));
    }
}
