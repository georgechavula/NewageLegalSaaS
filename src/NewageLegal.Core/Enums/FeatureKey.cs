namespace NewageLegal.Core.Enums;

/// <summary>
/// All feature toggles in the system.
/// Used by FeatureResolver to determine what's enabled for a given tenant's OrgType.
/// </summary>
public enum FeatureKey
{
    // ── Core (always on) ──────────────────────────────────────────────────────
    Clients            = 0,
    Cases              = 1,
    Tasks              = 2,
    DocumentLibrary    = 3,
    Users              = 4,
    Reports            = 5,
    Dashboard          = 6,

    // ── Billing suite (LawFirm only) ──────────────────────────────────────────
    Timesheets         = 100,
    Invoicing          = 101,
    Disbursements      = 102,
    Payments           = 103,
    Services           = 104,

    // ── Accounting (LawFirm + LegalAidNGO optional) ───────────────────────────
    Accounting         = 200,
    ChartOfAccounts    = 201,
    Journals           = 202,

    // ── Communication (all) ───────────────────────────────────────────────────
    SmsNotifications   = 300,
    EmailNotifications = 301,

    // ── Scheduling (all) ──────────────────────────────────────────────────────
    Calendar           = 400,
    CourtDates         = 401,

    // ── Templates (all) ───────────────────────────────────────────────────────
    FormTemplates      = 500,
    DocumentGeneration = 501,

    // ── LegalAidNGO specific ──────────────────────────────────────────────────
    ClientBiodata      = 600,
    CaseCategorisation = 601,
    IntakeForms        = 602,
    ReferralManagement = 603,
    CaseOutcomes       = 604,
    VolunteerRole      = 605,
    WhatsAppIntegration = 606,
    ChichewaLanguage   = 607
}
