using NewageLegal.Core.Enums;

namespace NewageLegal.Core.Abstractions;

public interface ITenantContext
{
    /// <summary>True once SetTenant has been called.</summary>
    bool IsResolved { get; }

    Guid TenantId { get; }
    string TenantName { get; }
    string Subdomain { get; }
    OrgType OrgType { get; }
    string ConnectionString { get; }
    bool IsInTrial { get; }
    bool IsTrialExpired { get; }
    int TrialDaysRemaining { get; }
    SubscriptionStatus SubscriptionStatus { get; }


    void SetTenant(TenantContextInfo tenant);
}


public record TenantContextInfo(
    Guid TenantId,
    string TenantName,
    string Subdomain,
    OrgType OrgType,
    string ConnectionString,
    bool IsInTrial,
    bool IsTrialExpired,
    int TrialDaysRemaining,
    SubscriptionStatus SubscriptionStatus
);
