using NewageLegal.Core.Enums;

namespace NewageLegal.Core.Abstractions;

/// <summary>
/// Decides whether a feature is enabled for a given tenant or OrgType.
/// Single source of truth for feature gating across menu, routes, and UI.
/// </summary>
public interface IFeatureResolver
{
    /// <summary>Check a feature for the current tenant (via ITenantContext).</summary>
    bool IsEnabled(FeatureKey feature);

    /// <summary>Check a feature for a specific OrgType without touching context.</summary>
    bool IsEnabledFor(FeatureKey feature, OrgType orgType);

    /// <summary>Return all features enabled for a given OrgType.</summary>
    IReadOnlyList<FeatureKey> GetEnabledFeatures(OrgType orgType);
}
