using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Core.Models.Tasks;
using NewageLegal.Data.TenantDb;

namespace NewageLegal.Services.Provisioning;

/// <summary>
/// Seeds default lookup data into a newly created tenant database.
/// Called from TenantProvisioningService after migrations are applied.
/// </summary>
public static class TenantLookupSeeder
{
    public static async Task SeedAsync(TenantDbContext db)
    {
        await SeedCaseStatusesAsync(db);
        await SeedPracticeAreasAsync(db);
        await SeedTaskStatusesAsync(db);
        await SeedTaskPrioritiesAsync(db);
        await SeedTimesheetActivitiesAsync(db);
        await SeedTenantSettingsAsync(db);
        await SeedCurrenciesAsync(db);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCaseStatusesAsync(TenantDbContext db)
    {
        if (await db.CaseStatuses.AnyAsync()) return;

        db.CaseStatuses.AddRange(
            new CaseStatus { Name = "Open",        ColorHex = "#28a745", IsDefault = true,  SortOrder = 1 },
            new CaseStatus { Name = "In Progress", ColorHex = "#007bff", IsDefault = false, SortOrder = 2 },
            new CaseStatus { Name = "Pending",     ColorHex = "#fd7e14", IsDefault = false, SortOrder = 3 },
            new CaseStatus { Name = "Referred",    ColorHex = "#6f42c1", IsDefault = false, SortOrder = 4 },
            new CaseStatus { Name = "On Hold",     ColorHex = "#6c757d", IsDefault = false, SortOrder = 5 },
            new CaseStatus { Name = "Closed",      ColorHex = "#dc3545", IsDefault = false, SortOrder = 6 },
            new CaseStatus { Name = "Archived",    ColorHex = "#adb5bd", IsDefault = false, SortOrder = 7 }
        );
    }

    private static async Task SeedPracticeAreasAsync(TenantDbContext db)
    {
        if (await db.PracticeAreas.AnyAsync()) return;

        db.PracticeAreas.AddRange(
            new PracticeArea { Name = "Civil Litigation",       IsActive = true },
            new PracticeArea { Name = "Criminal Law",           IsActive = true },
            new PracticeArea { Name = "Family Law",             IsActive = true },
            new PracticeArea { Name = "Commercial Law",         IsActive = true },
            new PracticeArea { Name = "Property Law",           IsActive = true },
            new PracticeArea { Name = "Employment Law",         IsActive = true },
            new PracticeArea { Name = "Constitutional Law",     IsActive = true },
            new PracticeArea { Name = "Human Rights",           IsActive = true },
            new PracticeArea { Name = "GBV / Domestic Violence",IsActive = true },
            new PracticeArea { Name = "Child Custody",          IsActive = true },
            new PracticeArea { Name = "Maintenance",            IsActive = true },
            new PracticeArea { Name = "Estate & Probate",       IsActive = true },
            new PracticeArea { Name = "Corporate Law",          IsActive = true },
            new PracticeArea { Name = "Administrative Law",     IsActive = true },
            new PracticeArea { Name = "General",                IsActive = true }
        );
    }

    private static async Task SeedTaskStatusesAsync(TenantDbContext db)
    {
        if (await db.TaskStatuses.AnyAsync()) return;

        db.TaskStatuses.AddRange(
            new NewageLegal.Core.Models.Tasks.TaskStatus { Name = "To Do", ColorHex = "#6c757d", SortOrder = 1, IsCompletedState = false },
            new NewageLegal.Core.Models.Tasks.TaskStatus { Name = "In Progress", ColorHex = "#007bff", SortOrder = 2, IsCompletedState = false },
            new NewageLegal.Core.Models.Tasks.TaskStatus { Name = "Blocked", ColorHex = "#dc3545", SortOrder = 3, IsCompletedState = false },
            new NewageLegal.Core.Models.Tasks.TaskStatus { Name = "Under Review", ColorHex = "#fd7e14", SortOrder = 4, IsCompletedState = false },
            new NewageLegal.Core.Models.Tasks.TaskStatus { Name = "Done", ColorHex = "#28a745", SortOrder = 5, IsCompletedState = true },
            new NewageLegal.Core.Models.Tasks.TaskStatus { Name = "Cancelled", ColorHex = "#adb5bd", SortOrder = 6, IsCompletedState = true }
        );
    }

    private static async Task SeedTaskPrioritiesAsync(TenantDbContext db)
    {
        if (await db.TaskPriorities.AnyAsync()) return;

        db.TaskPriorities.AddRange(
            new TaskPriority { Name = "Low",      ColorHex = "#6c757d", SortOrder = 1 },
            new TaskPriority { Name = "Normal",   ColorHex = "#007bff", SortOrder = 2 },
            new TaskPriority { Name = "High",     ColorHex = "#fd7e14", SortOrder = 3 },
            new TaskPriority { Name = "Urgent",   ColorHex = "#dc3545", SortOrder = 4 }
        );
    }

    private static async Task SeedTimesheetActivitiesAsync(TenantDbContext db)
    {
        if (await db.TimesheetActivities.AnyAsync()) return;

        db.TimesheetActivities.AddRange(
            new Core.Models.Core.TimesheetActivity { Name = "Legal Research",      SortOrder = 1, IsActive = true },
            new Core.Models.Core.TimesheetActivity { Name = "Drafting",            SortOrder = 2, IsActive = true },
            new Core.Models.Core.TimesheetActivity { Name = "Court Attendance",    SortOrder = 3, IsActive = true },
            new Core.Models.Core.TimesheetActivity { Name = "Client Meeting",      SortOrder = 4, IsActive = true },
            new Core.Models.Core.TimesheetActivity { Name = "Document Review",     SortOrder = 5, IsActive = true },
            new Core.Models.Core.TimesheetActivity { Name = "Correspondence",      SortOrder = 6, IsActive = true },
            new Core.Models.Core.TimesheetActivity { Name = "Negotiation",         SortOrder = 7, IsActive = true },
            new Core.Models.Core.TimesheetActivity { Name = "Administrative",      SortOrder = 8, IsActive = true }
        );
    }

    private static async Task SeedTenantSettingsAsync(TenantDbContext db)
    {
        if (await db.TenantSettings.AnyAsync()) return;

        db.TenantSettings.Add(new Core.Models.Core.TenantSettings
        {
            Id = 1,
            FirmName = string.Empty,
            DefaultCurrency = "MWK",
            TaxLabel = "VAT",
            TaxRate = 16.5m,
            InvoicePrefix = "INV-",
            InvoiceNextNumber = 1,
            TimeZone = "Africa/Blantyre",
            BillingEnabled = true,
            LevyLabel = "MLS Levy",
            LevyRate = 1m,
            LevyEnabled = true
        });
    }

    private static async Task SeedCurrenciesAsync(TenantDbContext db)
    {
        if (await db.Currencies.AnyAsync()) return;

        db.Currencies.AddRange(
            new Currency { Code = "MWK", Name = "Malawian Kwacha", Symbol = "MK", SymbolPosition = "before", DecimalPlaces = 2, IsActive = true },
            new Currency { Code = "USD", Name = "US Dollar", Symbol = "$", SymbolPosition = "before", DecimalPlaces = 2, IsActive = true },
            new Currency { Code = "GBP", Name = "British Pound", Symbol = "£", SymbolPosition = "before", DecimalPlaces = 2, IsActive = true },
            new Currency { Code = "EUR", Name = "Euro", Symbol = "€", SymbolPosition = "before", DecimalPlaces = 2, IsActive = true },
            new Currency { Code = "ZAR", Name = "South African Rand", Symbol = "R", SymbolPosition = "before", DecimalPlaces = 2, IsActive = true },
            new Currency { Code = "KES", Name = "Kenyan Shilling", Symbol = "KSh", SymbolPosition = "before", DecimalPlaces = 2, IsActive = true },
            new Currency { Code = "TZS", Name = "Tanzanian Shilling", Symbol = "TSh", SymbolPosition = "before", DecimalPlaces = 2, IsActive = true },
            new Currency { Code = "ZMW", Name = "Zambian Kwacha", Symbol = "ZK", SymbolPosition = "before", DecimalPlaces = 2, IsActive = true }
        );
    }
}
