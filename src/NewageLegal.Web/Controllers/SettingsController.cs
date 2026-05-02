using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;
using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Settings;
using TaskPriority = NewageLegal.Core.Models.Tasks.TaskPriority;
using TaskStatus = NewageLegal.Core.Models.Tasks.TaskStatus;

namespace NewageLegal.Web.Controllers;

[Authorize(Roles = "SuperAdmin,Partner,Manager,Director,Head of Legal")]
public class SettingsController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenant;

    public SettingsController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager,
        ITenantContext tenant)
    {
        _db = db;
        _userManager = userManager;
        _tenant = tenant;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(string tab = "firm")
    {
        var vm = await BuildIndexViewModelAsync();
        vm.ActiveTab = tab;
        ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
        return View(vm);
    }

    // ── FIRM SETTINGS ─────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveFirmSettings(FirmSettingsViewModel fs)
    {
        if (!ModelState.IsValid)
        {
            var index = await BuildIndexViewModelAsync();
            index.FirmSettings = fs;
            index.ActiveTab = "firm";
            ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
            return View("Index", index);
        }

        var settings = await _db.TenantSettings.FirstOrDefaultAsync();

        if (settings == null)
        {
            settings = new TenantSettings
            {
                Id = 1,
                FirmName = fs.FirmName,
                DefaultCurrency = fs.DefaultCurrency,
                TaxLabel = fs.TaxLabel,
                TaxRate = fs.TaxRate,
                LevyLabel = fs.LevyLabel,
                LevyRate = fs.LevyRate,
                LevyEnabled = fs.LevyEnabled,
                InvoicePrefix = fs.InvoicePrefix,
                InvoiceNextNumber = fs.InvoiceNextNumber,
                TimeZone = fs.TimeZone,
                BillingEnabled = fs.BillingEnabled,
                PrimaryColor = fs.PrimaryColor,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.TenantSettings.Add(settings);
        }
        else
        {
            settings.FirmName = fs.FirmName;
            settings.DefaultCurrency = fs.DefaultCurrency;
            settings.TaxLabel = fs.TaxLabel;
            settings.TaxRate = fs.TaxRate;
            settings.LevyLabel = fs.LevyLabel;
            settings.LevyRate = fs.LevyRate;
            settings.LevyEnabled = fs.LevyEnabled;
            settings.InvoicePrefix = fs.InvoicePrefix;
            settings.InvoiceNextNumber = fs.InvoiceNextNumber;
            settings.TimeZone = fs.TimeZone;
            settings.BillingEnabled = fs.BillingEnabled;
            settings.PrimaryColor = fs.PrimaryColor;
            settings.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        await LogAsync(SystemModule.Admin, EventType.Success, "Firm settings updated");

        TempData["Success"] = "Settings saved successfully.";
        return RedirectToAction(nameof(Index), new { tab = "firm" });
    }

    // ── PRACTICE AREAS ────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePracticeArea(PracticeAreaViewModel vm)
    {
        if (vm.Id == 0)
        {
            _db.PracticeAreas.Add(new PracticeArea
            {
                Name = vm.Name.Trim(),
                IsActive = vm.IsActive
            });
        }
        else
        {
            var area = await _db.PracticeAreas.FindAsync(vm.Id);
            if (area == null) return NotFound();
            area.Name = vm.Name.Trim();
            area.IsActive = vm.IsActive;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = "Practice area saved.";
        return RedirectToAction(nameof(Index), new { tab = "practiceareas" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePracticeArea(int id)
    {
        var area = await _db.PracticeAreas.FindAsync(id);
        if (area != null)
        {
            var inUse = await _db.Cases.AnyAsync(c => c.PracticeAreaId == id && !c.IsDeleted);
            if (inUse)
            {
                TempData["Error"] = $"Cannot delete '{area.Name}' — it is used by one or more cases.";
                return RedirectToAction(nameof(Index), new { tab = "practiceareas" });
            }
            _db.PracticeAreas.Remove(area);
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "Practice area deleted.";
        return RedirectToAction(nameof(Index), new { tab = "practiceareas" });
    }

    // ── CASE STATUSES ─────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCaseStatus(CaseStatusViewModel vm)
    {
        if (vm.Id == 0)
        {
            _db.CaseStatuses.Add(new CaseStatus
            {
                Name = vm.Name.Trim(),
                ColorHex = vm.ColorHex,
                IsDefault = vm.IsDefault,
                SortOrder = vm.SortOrder
            });
        }
        else
        {
            var status = await _db.CaseStatuses.FindAsync(vm.Id);
            if (status == null) return NotFound();
            status.Name = vm.Name.Trim();
            status.ColorHex = vm.ColorHex;
            status.IsDefault = vm.IsDefault;
            status.SortOrder = vm.SortOrder;
        }

        // If setting as default, clear other defaults
        if (vm.IsDefault)
        {
            var others = await _db.CaseStatuses
                .Where(s => s.Id != vm.Id && s.IsDefault)
                .ToListAsync();
            others.ForEach(s => s.IsDefault = false);
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = "Case status saved.";
        return RedirectToAction(nameof(Index), new { tab = "casestatuses" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCaseStatus(int id)
    {
        var status = await _db.CaseStatuses.FindAsync(id);
        if (status != null)
        {
            var inUse = await _db.Cases.AnyAsync(c => c.CaseStatusId == id && !c.IsDeleted);
            if (inUse)
            {
                TempData["Error"] = $"Cannot delete '{status.Name}' — it is used by one or more cases.";
                return RedirectToAction(nameof(Index), new { tab = "casestatuses" });
            }
            _db.CaseStatuses.Remove(status);
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "Case status deleted.";
        return RedirectToAction(nameof(Index), new { tab = "casestatuses" });
    }

    // ── TASK STATUSES ─────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTaskStatus(TaskStatusViewModel vm)
    {
        if (vm.Id == 0)
        {
            _db.TaskStatuses.Add(new TaskStatus
            {
                Name = vm.Name.Trim(),
                ColorHex = vm.ColorHex,
                SortOrder = vm.SortOrder,
                IsCompletedState = vm.IsCompletedState
            });
        }
        else
        {
            var status = await _db.TaskStatuses.FindAsync(vm.Id);
            if (status == null) return NotFound();
            status.Name = vm.Name.Trim();
            status.ColorHex = vm.ColorHex;
            status.SortOrder = vm.SortOrder;
            status.IsCompletedState = vm.IsCompletedState;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = "Task status saved.";
        return RedirectToAction(nameof(Index), new { tab = "taskstatuses" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTaskStatus(int id)
    {
        var status = await _db.TaskStatuses.FindAsync(id);
        if (status != null)
        {
            _db.TaskStatuses.Remove(status);
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "Task status deleted.";
        return RedirectToAction(nameof(Index), new { tab = "taskstatuses" });
    }

    // ── TASK PRIORITIES ───────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTaskPriority(TaskPriorityViewModel vm)
    {
        if (vm.Id == 0)
        {
            _db.TaskPriorities.Add(new TaskPriority
            {
                Name = vm.Name.Trim(),
                ColorHex = vm.ColorHex,
                SortOrder = vm.SortOrder
            });
        }
        else
        {
            var priority = await _db.TaskPriorities.FindAsync(vm.Id);
            if (priority == null) return NotFound();
            priority.Name = vm.Name.Trim();
            priority.ColorHex = vm.ColorHex;
            priority.SortOrder = vm.SortOrder;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = "Task priority saved.";
        return RedirectToAction(nameof(Index), new { tab = "taskpriorities" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTaskPriority(int id)
    {
        var priority = await _db.TaskPriorities.FindAsync(id);
        if (priority != null)
        {
            _db.TaskPriorities.Remove(priority);
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "Task priority deleted.";
        return RedirectToAction(nameof(Index), new { tab = "taskpriorities" });
    }

    // ── SERVICES (LawFirm only) ───────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveService(ServiceViewModel vm)
    {
        if (vm.Id == Guid.Empty)
        {
            var userId = Guid.Parse(_userManager.GetUserId(User)!);
            _db.Services.Add(new Service
            {
                Code = vm.Code.Trim().ToUpper(),
                Name = vm.Name.Trim(),
                Description = vm.Description,
                DefaultUnitPrice = vm.DefaultUnitPrice,
                Unit = vm.Unit,
                TaxApplicable = vm.TaxApplicable,
                IsActive = vm.IsActive,
                CreatedByUserId = userId
            });
        }
        else
        {
            var service = await _db.Services.FindAsync(vm.Id);
            if (service == null) return NotFound();
            service.Code = vm.Code.Trim().ToUpper();
            service.Name = vm.Name.Trim();
            service.Description = vm.Description;
            service.DefaultUnitPrice = vm.DefaultUnitPrice;
            service.Unit = vm.Unit;
            service.TaxApplicable = vm.TaxApplicable;
            service.IsActive = vm.IsActive;
            service.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = "Service saved.";
        return RedirectToAction(nameof(Index), new { tab = "services" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteService(Guid id)
    {
        var service = await _db.Services.FindAsync(id);
        if (service != null)
        {
            service.IsDeleted = true;
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "Service deleted.";
        return RedirectToAction(nameof(Index), new { tab = "services" });
    }

    // ── TIMESHEET ACTIVITIES ──────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddActivity(string name, int sortOrder)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            _db.TimesheetActivities.Add(new TimesheetActivity
            {
                Name = name.Trim(),
                SortOrder = sortOrder,
                IsActive = true
            });
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Activity '{name}' added.";
        }
        return RedirectToAction(nameof(Index), new { tab = "activities" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActivity(int id)
    {
        var activity = await _db.TimesheetActivities.FindAsync(id);
        if (activity != null)
        {
            activity.IsActive = !activity.IsActive;
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index), new { tab = "activities" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteActivity(int id)
    {
        var activity = await _db.TimesheetActivities.FindAsync(id);
        if (activity != null)
        {
            _db.TimesheetActivities.Remove(activity);
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index), new { tab = "activities" });
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<SettingsIndexViewModel> BuildIndexViewModelAsync()
    {
        var settings = await _db.TenantSettings.FirstOrDefaultAsync()
            ?? new TenantSettings();

        var currencies = await _db.Currencies
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Code,
                Text = $"{c.Code} — {c.Name} ({c.Symbol})"
            }).ToListAsync();

        var isLawFirm = _tenant.OrgType == OrgType.LawFirm;

        var vm = new SettingsIndexViewModel
        {
            FirmSettings = new FirmSettingsViewModel
            {
                FirmName = settings.FirmName,
                DefaultCurrency = settings.DefaultCurrency,
                TaxLabel = settings.TaxLabel,
                TaxRate = settings.TaxRate,
                LevyLabel = settings.LevyLabel,
                LevyRate = settings.LevyRate,
                LevyEnabled = settings.LevyEnabled,
                InvoicePrefix = settings.InvoicePrefix,
                InvoiceNextNumber = settings.InvoiceNextNumber,
                TimeZone = settings.TimeZone,
                BillingEnabled = settings.BillingEnabled,
                PrimaryColor = settings.PrimaryColor,
                AvailableCurrencies = currencies
            },
            PracticeAreas = await _db.PracticeAreas
                .OrderBy(p => p.Name).ToListAsync(),
            CaseStatuses = await _db.CaseStatuses
                .OrderBy(s => s.SortOrder).ToListAsync(),
            TaskStatuses = await _db.TaskStatuses
                .OrderBy(s => s.SortOrder).ToListAsync(),
            TaskPriorities = await _db.TaskPriorities
                .OrderBy(p => p.SortOrder).ToListAsync(),
            Services = isLawFirm
                ? await _db.Services
                    .Where(s => !s.IsDeleted)
                    .OrderBy(s => s.Code).ToListAsync()
                : new(),
            TimesheetActivities = isLawFirm
                ? await _db.TimesheetActivities
                    .OrderBy(a => a.SortOrder).ToListAsync()
                : new()
        };

        return vm;
    }

    private async Task LogAsync(SystemModule module, EventType type, string message)
    {
        var user = await _userManager.GetUserAsync(User);
        _db.EventLogs.Add(new EventLog
        {
            Event = message,
            EventType = type,
            Module = module,
            UserId = user?.Id,
            UserName = user?.Email
        });
        await _db.SaveChangesAsync();
    }
}
