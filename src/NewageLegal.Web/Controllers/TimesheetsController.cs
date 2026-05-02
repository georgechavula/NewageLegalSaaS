using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Core.Models.Timesheets;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Timesheets;
using TaskScope = NewageLegal.Core.Models.Tasks.TaskScope;

namespace NewageLegal.Web.Controllers;

[Authorize]
public class TimesheetsController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TimesheetsController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(
        Guid? caseId, Guid? userId, string? status,
        string? from, string? to, string? mine)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var isManager = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Manager");

        var query = _db.TimesheetEntries
            .Include(t => t.Case)
            .Include(t => t.User)
            .Include(t => t.Activity)
            .Where(t => !t.IsDeleted)
            .AsQueryable();

        if (!isManager)
            query = query.Where(t => t.UserId == currentUserId);
        else if (mine == "true")
            query = query.Where(t => t.UserId == currentUserId);

        if (caseId.HasValue)
            query = query.Where(t => t.CaseId == caseId);

        if (userId.HasValue && isManager)
            query = query.Where(t => t.UserId == userId);

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<ApprovalStatus>(status, out var approvalStatus))
            query = query.Where(t => t.ApprovalStatus == approvalStatus);

        if (!string.IsNullOrWhiteSpace(from) &&
            DateOnly.TryParse(from, out var fromDate))
            query = query.Where(t => t.WorkDate >= fromDate);

        if (!string.IsNullOrWhiteSpace(to) &&
            DateOnly.TryParse(to, out var toDate))
            query = query.Where(t => t.WorkDate <= toDate);

        var entries = await query
            .OrderByDescending(t => t.WorkDate)
            .ThenByDescending(t => t.CreatedAt)
            .Select(t => new TimesheetListViewModel
            {
                Id = t.Id,
                CaseId = t.CaseId,
                ActivityName = t.Activity != null ? t.Activity.Name : null,
                CaseNumber = t.Case != null ? t.Case.CaseNumber : "Admin Time",
                CaseTitle = t.Case != null ? t.Case.Title : "Firm Administration",
                UserId = t.UserId,
                GrinderName = t.User.FirstName + " " + t.User.LastName,
                WorkDate = t.WorkDate,
                DurationMinutes = t.DurationMinutes,
                Description = t.Description,
                ChargeRateApplied = t.ChargeRateApplied,
                GrossAmount = t.GrossAmount,
                IsBillable = t.IsBillable,
                ApprovalStatus = t.ApprovalStatus,
                IsIncludedOnInvoice = t.IsIncludedOnInvoice,
                CreatedAt = t.CreatedAt
            })
            .ToListAsync();

        ViewBag.TotalMinutes = entries.Sum(e => e.DurationMinutes);
        ViewBag.TotalValue = entries.Sum(e => e.GrossAmount);
        ViewBag.PendingCount = entries.Count(e =>
            e.ApprovalStatus == ApprovalStatus.Pending);
        ViewBag.ApprovedMinutes = entries
            .Where(e => e.ApprovalStatus == ApprovalStatus.Approved)
            .Sum(e => e.DurationMinutes);

        ViewBag.Cases = await _db.Cases
            .Where(c => !c.IsDeleted)
            .OrderBy(c => c.CaseNumber)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.CaseNumber + " — " + c.Title
            }).ToListAsync();

        ViewBag.Users = isManager
            ? await _db.Users
                .Where(u => u.IsActive && !u.IsDeleted)
                .OrderBy(u => u.FirstName)
                .Select(u => new SelectListItem
                {
                    Value = u.Id.ToString(),
                    Text = u.FirstName + " " + u.LastName
                }).ToListAsync()
            : new List<SelectListItem>();

        ViewBag.CaseId = caseId;
        ViewBag.UserId = userId;
        ViewBag.Status = status;
        ViewBag.From = from;
        ViewBag.To = to;
        ViewBag.Mine = mine;
        ViewBag.IsManager = isManager;
        ViewBag.TotalCount = entries.Count;

        return View(entries);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Create(Guid? caseId)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var vm = await BuildFormViewModelAsync(currentUserId, caseId);
        if (caseId.HasValue) vm.IsAdminTime = false;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TimesheetFormViewModel vm)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        if (!vm.IsAdminTime && !vm.CaseId.HasValue)
            ModelState.AddModelError("CaseId", "Please select a case.");

        if (!ModelState.IsValid)
        {
            vm = await BuildFormViewModelAsync(currentUserId, vm.CaseId, vm);
            return View(vm);
        }

        decimal chargeRate = 0;
        decimal grossAmount = 0;

        if (!vm.IsAdminTime && vm.CaseId.HasValue)
        {
            var teamMember = await _db.CaseTeamMembers
                .FirstOrDefaultAsync(m =>
                    m.CaseId == vm.CaseId &&
                    m.UserId == currentUserId &&
                    m.IsActive);

            chargeRate = vm.ChargeRateApplied > 0
                ? vm.ChargeRateApplied
                : teamMember?.EffectiveChargeRate ?? 0;

            grossAmount = (vm.DurationMinutes / 60m) * chargeRate;
        }

        var entry = new TimesheetEntry
        {
            CaseId = vm.IsAdminTime ? null : vm.CaseId,
            UserId = currentUserId,
            TaskId = vm.TaskId,
            ActivityId = vm.ActivityId,
            WorkDate = vm.WorkDate,
            StartTime = vm.StartTime,
            EndTime = vm.EndTime,
            DurationMinutes = vm.DurationMinutes,
            Description = vm.Description,
            ChargeRateApplied = chargeRate,
            GrossAmount = grossAmount,
            IsBillable = vm.IsAdminTime ? false : vm.IsBillable,
            ApprovalStatus = ApprovalStatus.Pending,
            CreatedByUserId = currentUserId,
            UpdatedByUserId = currentUserId
        };

        _db.TimesheetEntries.Add(entry);
        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Timesheets, EventType.Success,
            vm.IsAdminTime
                ? "Admin time entry created"
                : $"Timesheet entry created for case {vm.CaseId}",
            entry.Id, "TimesheetEntry");

        TempData["Success"] = "Time entry logged successfully.";

        if (!vm.IsAdminTime && vm.CaseId.HasValue)
            return RedirectToAction(nameof(Index), new { caseId = vm.CaseId });

        return RedirectToAction(nameof(Index));
    }

    // ── EDIT ──────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var entry = await _db.TimesheetEntries
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (entry == null) return NotFound();

        if (entry.UserId != currentUserId &&
            !User.IsInRole("SuperAdmin") && !User.IsInRole("Partner"))
        {
            TempData["Error"] = "You can only edit your own timesheet entries.";
            return RedirectToAction(nameof(Index));
        }

        if (entry.ApprovalStatus != ApprovalStatus.Pending &&
            entry.ApprovalStatus != ApprovalStatus.Queried &&
            !User.IsInRole("SuperAdmin") && !User.IsInRole("Partner"))
        {
            TempData["Error"] = "Only pending or queried entries can be edited.";
            return RedirectToAction(nameof(Index));
        }

        var vm = await BuildFormViewModelAsync(currentUserId, entry.CaseId);
        vm.Id = entry.Id;
        vm.IsAdminTime = !entry.CaseId.HasValue;
        vm.CaseId = entry.CaseId;
        vm.TaskId = entry.TaskId;
        vm.ActivityId = entry.ActivityId ?? 0;
        vm.WorkDate = entry.WorkDate;
        vm.StartTime = entry.StartTime;
        vm.EndTime = entry.EndTime;
        vm.DurationMinutes = entry.DurationMinutes;
        vm.Description = entry.Description;
        vm.IsBillable = entry.IsBillable;
        vm.ChargeRateApplied = entry.ChargeRateApplied;

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, TimesheetFormViewModel vm)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        if (!ModelState.IsValid)
        {
            vm = await BuildFormViewModelAsync(currentUserId, vm.CaseId, vm);
            return View(vm);
        }

        var entry = await _db.TimesheetEntries
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (entry == null) return NotFound();

        var grossAmount = (vm.DurationMinutes / 60m) * vm.ChargeRateApplied;

        entry.TaskId = vm.TaskId;
        entry.ActivityId = vm.ActivityId;
        entry.WorkDate = vm.WorkDate;
        entry.StartTime = vm.StartTime;
        entry.EndTime = vm.EndTime;
        entry.DurationMinutes = vm.DurationMinutes;
        entry.Description = vm.Description;
        entry.IsBillable = vm.IsBillable;
        entry.ChargeRateApplied = vm.ChargeRateApplied;
        entry.GrossAmount = grossAmount;
        entry.ApprovalStatus = ApprovalStatus.Pending;
        entry.UpdatedAt = DateTime.UtcNow;
        entry.UpdatedByUserId = currentUserId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Timesheets, EventType.Success,
            "Timesheet entry updated", id, "TimesheetEntry");

        TempData["Success"] = "Time entry updated successfully.";
        return RedirectToAction(nameof(Index), new { caseId = entry.CaseId });
    }

    // ── DELETE ────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var entry = await _db.TimesheetEntries
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (entry == null) return NotFound();

        if (entry.IsIncludedOnInvoice)
        {
            TempData["Error"] = "Cannot delete an entry included on an invoice.";
            return RedirectToAction(nameof(Index));
        }

        entry.IsDeleted = true;
        entry.DeletedAt = DateTime.UtcNow;
        entry.DeletedByUserId = currentUserId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Timesheets, EventType.Success,
            "Timesheet entry deleted", id, "TimesheetEntry");

        TempData["Success"] = "Time entry deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ── APPROVE ───────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager")]
    public async Task<IActionResult> Approve(Guid id, string? notes)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var entry = await _db.TimesheetEntries
            .Include(t => t.Case).ThenInclude(c => c!.TeamMembers)
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (entry == null) return NotFound();

        var canApprove = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
            !entry.CaseId.HasValue ||
            (entry.Case != null && entry.Case.TeamMembers.Any(m =>
                m.UserId == currentUserId && m.CanApproveTime && m.IsActive));

        if (!canApprove)
        {
            TempData["Error"] = "You do not have approval rights on this case.";
            return RedirectToAction(nameof(Index), new { caseId = entry.CaseId });
        }

        entry.ApprovalStatus = ApprovalStatus.Approved;
        entry.ApprovedByUserId = currentUserId;
        entry.ApprovedAt = DateTime.UtcNow;
        entry.ApprovalNotes = notes;
        entry.UpdatedAt = DateTime.UtcNow;
        entry.UpdatedByUserId = currentUserId;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Time entry approved.";
        return RedirectToAction(nameof(Index),
            new { caseId = entry.CaseId, status = "Pending" });
    }

    // ── REJECT ────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager")]
    public async Task<IActionResult> Reject(Guid id, string? notes)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var entry = await _db.TimesheetEntries
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (entry == null) return NotFound();

        entry.ApprovalStatus = ApprovalStatus.Rejected;
        entry.ApprovedByUserId = currentUserId;
        entry.ApprovedAt = DateTime.UtcNow;
        entry.ApprovalNotes = notes;
        entry.UpdatedAt = DateTime.UtcNow;
        entry.UpdatedByUserId = currentUserId;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Time entry rejected.";
        return RedirectToAction(nameof(Index),
            new { caseId = entry.CaseId, status = "Pending" });
    }

    // ── QUERY ─────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager")]
    public async Task<IActionResult> Query(Guid id, string notes)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var entry = await _db.TimesheetEntries
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (entry == null) return NotFound();

        entry.ApprovalStatus = ApprovalStatus.Queried;
        entry.ApprovalNotes = notes;
        entry.UpdatedAt = DateTime.UtcNow;
        entry.UpdatedByUserId = currentUserId;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Time entry marked as queried.";
        return RedirectToAction(nameof(Index),
            new { caseId = entry.CaseId, status = "Pending" });
    }

    // ── SUMMARY ───────────────────────────────────────────────────────────────
    [Authorize(Roles = "SuperAdmin,Partner,Manager,Accounts")]
    public async Task<IActionResult> Summary()
    {
        var summary = await _db.Cases
            .Where(c => !c.IsDeleted)
            .Select(c => new TimesheetSummaryViewModel
            {
                CaseId = c.Id,
                CaseNumber = c.CaseNumber,
                CaseTitle = c.Title,
                ClientName = c.Client.DisplayName,
                BillingType = c.BillingType.ToString(),
                TotalMinutes = c.TimesheetEntries
                    .Where(t => !t.IsDeleted).Sum(t => t.DurationMinutes),
                PendingMinutes = c.TimesheetEntries
                    .Where(t => !t.IsDeleted &&
                        t.ApprovalStatus == ApprovalStatus.Pending)
                    .Sum(t => t.DurationMinutes),
                ApprovedMinutes = c.TimesheetEntries
                    .Where(t => !t.IsDeleted &&
                        t.ApprovalStatus == ApprovalStatus.Approved)
                    .Sum(t => t.DurationMinutes),
                BilledMinutes = c.TimesheetEntries
                    .Where(t => !t.IsDeleted && t.IsIncludedOnInvoice)
                    .Sum(t => t.DurationMinutes),
                TotalValue = c.TimesheetEntries
                    .Where(t => !t.IsDeleted).Sum(t => t.GrossAmount),
                ApprovedValue = c.TimesheetEntries
                    .Where(t => !t.IsDeleted &&
                        t.ApprovalStatus == ApprovalStatus.Approved)
                    .Sum(t => t.GrossAmount),
                EntryCount = c.TimesheetEntries.Count(t => !t.IsDeleted),
                PendingCount = c.TimesheetEntries.Count(t =>
                    !t.IsDeleted &&
                    t.ApprovalStatus == ApprovalStatus.Pending)
            })
            .Where(s => s.EntryCount > 0)
            .OrderByDescending(s => s.PendingCount)
            .ThenByDescending(s => s.TotalMinutes)
            .ToListAsync();

        return View(summary);
    }

    // ── AJAX HELPERS ──────────────────────────────────────────────────────────
    public async Task<IActionResult> GetCaseTasks(Guid caseId)
    {
        var tasks = await _db.Tasks
            .Where(t => !t.IsDeleted && t.CaseId == caseId)
            .OrderBy(t => t.Title)
            .Select(t => new { value = t.Id.ToString(), text = t.Title })
            .ToListAsync();

        return Json(tasks);
    }

    public async Task<IActionResult> GetChargeRate(Guid caseId)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var teamMember = await _db.CaseTeamMembers
            .FirstOrDefaultAsync(m =>
                m.CaseId == caseId &&
                m.UserId == currentUserId &&
                m.IsActive);

        return Json(new { rate = teamMember?.EffectiveChargeRate ?? 0 });
    }

    // ── QUICK VIEW (JSON for modal) ───────────────────────────────────────────
    public async Task<IActionResult> QuickView(Guid id)
    {
        var entry = await _db.TimesheetEntries
            .Include(t => t.Case)
            .Include(t => t.User)
            .Include(t => t.Activity)
            .Include(t => t.ApprovedBy)
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (entry == null) return NotFound();

        var task = entry.TaskId.HasValue
            ? await _db.Tasks.FindAsync(entry.TaskId.Value)
            : null;

        return Json(new
        {
            id = entry.Id,
            caseNumber = entry.Case?.CaseNumber ?? "Admin Time",
            caseTitle = entry.Case?.Title ?? "Firm Administration",
            caseId = entry.CaseId,
            activity = entry.Activity?.Name,
            isAdminTime = !entry.CaseId.HasValue,
            grinder = entry.User.FirstName + " " + entry.User.LastName,
            workDate = entry.WorkDate.ToString("dd MMM yyyy"),
            startTime = entry.StartTime?.ToString("HH:mm"),
            endTime = entry.EndTime?.ToString("HH:mm"),
            durationMinutes = entry.DurationMinutes,
            durationFormatted = $"{entry.DurationMinutes / 60}h {entry.DurationMinutes % 60}m",
            description = entry.Description,
            taskTitle = task?.Title,
            chargeRate = entry.ChargeRateApplied,
            grossAmount = entry.GrossAmount,
            isBillable = entry.IsBillable,
            approvalStatus = entry.ApprovalStatus.ToString(),
            approvalNotes = entry.ApprovalNotes,
            approvedBy = entry.ApprovedBy != null
                ? entry.ApprovedBy.FirstName + " " + entry.ApprovedBy.LastName
                : null,
            approvedAt = entry.ApprovedAt?.ToString("dd MMM yyyy HH:mm"),
            isIncludedOnInvoice = entry.IsIncludedOnInvoice,
            createdAt = entry.CreatedAt.ToString("dd MMM yyyy HH:mm")
        });
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<TimesheetFormViewModel> BuildFormViewModelAsync(
        Guid currentUserId,
        Guid? selectedCaseId = null,
        TimesheetFormViewModel? existing = null)
    {
        var vm = existing ?? new TimesheetFormViewModel();
        var isManager = User.IsInRole("SuperAdmin") || User.IsInRole("Partner");

        var casesQuery = _db.Cases.Where(c => !c.IsDeleted);
        if (!isManager)
            casesQuery = casesQuery.Where(c =>
                c.TeamMembers.Any(m => m.UserId == currentUserId && m.IsActive));

        var cases = await casesQuery
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new { c.Id, c.CaseNumber, c.Title })
            .ToListAsync();

        vm.Cases = cases.Select(c => new SelectListItem
        {
            Value = c.Id.ToString(),
            Text = c.CaseNumber + " — " + c.Title,
            Selected = selectedCaseId.HasValue && c.Id == selectedCaseId.Value
        }).ToList();

        vm.AdminTasks = await _db.Tasks
            .Where(t => !t.IsDeleted && t.TaskScope == TaskScope.FirmAdminTask)
            .OrderBy(t => t.Title)
            .Select(t => new SelectListItem
            {
                Value = t.Id.ToString(),
                Text = t.Title
            }).ToListAsync();

        vm.Activities = await _db.TimesheetActivities
            .Where(a => a.IsActive)
            .OrderBy(a => a.SortOrder)
            .Select(a => new SelectListItem
            {
                Value = a.Id.ToString(),
                Text = a.Name
            }).ToListAsync();

        if (selectedCaseId.HasValue)
        {
            vm.Tasks = await _db.Tasks
                .Where(t => !t.IsDeleted && t.CaseId == selectedCaseId)
                .OrderBy(t => t.Title)
                .Select(t => new SelectListItem
                {
                    Value = t.Id.ToString(),
                    Text = t.Title
                }).ToListAsync();
        }

        if (selectedCaseId.HasValue &&
            (existing == null || existing.ChargeRateApplied == 0))
        {
            var teamMember = await _db.CaseTeamMembers
                .FirstOrDefaultAsync(m =>
                    m.CaseId == selectedCaseId &&
                    m.UserId == currentUserId &&
                    m.IsActive);
            vm.ChargeRateApplied = teamMember?.EffectiveChargeRate ?? 0;
        }

        return vm;
    }

    private async Task LogAsync(SystemModule module, EventType type,
        string message, Guid? entityId = null, string? entityType = null)
    {
        var user = await _userManager.GetUserAsync(User);
        _db.EventLogs.Add(new EventLog
        {
            Event = message,
            EventType = type,
            Module = module,
            UserId = user?.Id,
            UserName = user?.Email,
            EntityId = entityId,
            EntityType = entityType
        });
        await _db.SaveChangesAsync();
    }
}
