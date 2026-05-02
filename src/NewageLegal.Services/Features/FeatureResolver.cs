using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;

namespace NewageLegal.Services.Features;

/// <summary>
/// Single source of truth for feature gating.
/// Maps (OrgType, FeatureKey) → bool. Edit this method to change the product surface
/// for any of the three organisation types.
/// </summary>
public class FeatureResolver : IFeatureResolver
{
    private readonly ITenantContext _tenantContext;

    public FeatureResolver(ITenantContext tenantContext)
    {
        _tenantContext = tenantContext;
    }

    public bool IsEnabled(FeatureKey feature)
    {
        if (!_tenantContext.IsResolved)
            return false;   // on platform routes, no tenant features are enabled

        return IsEnabledFor(feature, _tenantContext.OrgType);
    }

    public bool IsEnabledFor(FeatureKey feature, OrgType orgType) => feature switch
    {
        // ── Core — always on for any tenant ──────────────────────────────────
        FeatureKey.Clients            => true,
        FeatureKey.Cases              => true,
        FeatureKey.Tasks              => true,
        FeatureKey.DocumentLibrary    => true,
        FeatureKey.Users              => true,
        FeatureKey.Reports            => true,
        FeatureKey.Dashboard          => true,

        // ── Billing suite — LawFirm only ─────────────────────────────────────
        FeatureKey.Timesheets         => orgType == OrgType.LawFirm,
        FeatureKey.Invoicing          => orgType == OrgType.LawFirm,
        FeatureKey.Disbursements      => orgType == OrgType.LawFirm,
        FeatureKey.Payments           => orgType == OrgType.LawFirm,
        FeatureKey.Services           => orgType == OrgType.LawFirm,

        // ── Accounting — LawFirm + optional for NGOs who track grants ────────
        FeatureKey.Accounting         => orgType != OrgType.CorporateLegal,
        FeatureKey.ChartOfAccounts    => orgType != OrgType.CorporateLegal,
        FeatureKey.Journals           => orgType != OrgType.CorporateLegal,

        // ── Communication — all types ────────────────────────────────────────
        FeatureKey.SmsNotifications   => true,
        FeatureKey.EmailNotifications => true,

        // ── Scheduling — all types ───────────────────────────────────────────
        FeatureKey.Calendar           => true,
        FeatureKey.CourtDates         => true,

        // ── Templates — all types ────────────────────────────────────────────
        FeatureKey.FormTemplates      => true,
        FeatureKey.DocumentGeneration => true,

        // ── Legal Aid / NGO specific ─────────────────────────────────────────
        FeatureKey.ClientBiodata      => orgType == OrgType.LegalAidNGO,
        FeatureKey.CaseCategorisation => orgType == OrgType.LegalAidNGO,
        FeatureKey.IntakeForms        => orgType == OrgType.LegalAidNGO,
        FeatureKey.ReferralManagement => orgType == OrgType.LegalAidNGO,
        FeatureKey.CaseOutcomes       => orgType == OrgType.LegalAidNGO,
        FeatureKey.VolunteerRole      => orgType == OrgType.LegalAidNGO,
        FeatureKey.WhatsAppIntegration => orgType == OrgType.LegalAidNGO,
        FeatureKey.ChichewaLanguage   => orgType == OrgType.LegalAidNGO,

        _ => false
    };

    public IReadOnlyList<FeatureKey> GetEnabledFeatures(OrgType orgType) =>
        Enum.GetValues<FeatureKey>()
            .Where(f => IsEnabledFor(f, orgType))
            .ToList();
}
