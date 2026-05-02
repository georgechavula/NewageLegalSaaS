using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Core.Models.Timesheets;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Users;

namespace NewageLegal.Web.Controllers;

[Authorize(Roles = "SuperAdmin,Partner,Manager,Secretary,Director,Head of Legal")]
public class UsersController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly ITenantContext _tenant;

    public UsersController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        ITenantContext tenant)
    {
        _db = db;
        _userManager = userManager;
        _roleManager = roleManager;
        _tenant = tenant;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(
        string? search, string? role, string? status)
    {
        var users = await _userManager.Users
            .Where(u => !u.IsDeleted)
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
            .ToListAsync();

        var vmList = new List<UserListViewModel>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            var fullName = $"{u.FirstName} {u.LastName}".Trim();

            if (!string.IsNullOrWhiteSpace(search) &&
                !fullName.Contains(search, StringComparison.OrdinalIgnoreCase) &&
                !(u.Email ?? "").Contains(search, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!string.IsNullOrWhiteSpace(role) && !roles.Contains(role))
                continue;

            if (status == "active" && !u.IsActive) continue;
            if (status == "inactive" && u.IsActive) continue;

            vmList.Add(new UserListViewModel
            {
                Id = u.Id,
                FullName = fullName,
                Email = u.Email ?? string.Empty,
                Initials = u.Initials ?? fullName[..1],
                JobTitle = u.JobTitle,
                Department = u.Department,
                DefaultChargeRate = u.DefaultChargeRate,
                IsActive = u.IsActive,
                MustChangePassword = u.MustChangePassword,
                CreatedAt = u.CreatedAt,
                Roles = roles.ToList()
            });
        }

        ViewBag.Search = search;
        ViewBag.Role = role;
        ViewBag.Status = status;
        ViewBag.TotalCount = vmList.Count;
        ViewBag.ActiveCount = vmList.Count(u => u.IsActive);
        ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
        ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
        ViewBag.AvailableRoles = await _roleManager.Roles
            .OrderBy(r => r.Name)
            .Select(r => new SelectListItem
            {
                Value = r.Name,
                Text = r.Name
            }).ToListAsync();

        return View(vmList);
    }

    // ── DETAIL ────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Detail(Guid id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null || user.IsDeleted) return NotFound();

        var roles = await _userManager.GetRolesAsync(user);
        var fullName = $"{user.FirstName} {user.LastName}".Trim();

        var timesheetStats = await _db.TimesheetEntries
            .Where(t => t.UserId == id && !t.IsDeleted)
            .GroupBy(t => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Pending = g.Count(t =>
                    t.ApprovalStatus == ApprovalStatus.Pending),
                TotalMinutes = g.Sum(t => t.DurationMinutes)
            })
            .FirstOrDefaultAsync();

        var activeCases = await _db.CaseTeamMembers
            .Where(m => m.UserId == id && m.IsActive)
            .CountAsync();

        var openTasks = await _db.Tasks
            .Where(t => !t.IsDeleted &&
                t.Assignees.Any(a => a.UserId == id) &&
                !t.TaskStatus.IsCompletedState)
            .CountAsync();

        var timesheetByCases = await _db.TimesheetEntries
            .Where(t => t.UserId == id && !t.IsDeleted)
            .GroupBy(t => t.CaseId)
            .Select(g => new UserTimesheetSummary
            {
                CaseId = g.Key ?? Guid.Empty,
                CaseNumber = g.First().Case != null
                    ? g.First().Case!.CaseNumber : "Admin",
                TotalMinutes = g.Sum(t => t.DurationMinutes),
                TotalValue = g.Sum(t => t.GrossAmount)
            })
            .OrderByDescending(s => s.TotalMinutes)
            .Take(5)
            .ToListAsync();

        var vm = new UserDetailViewModel
        {
            Id = user.Id,
            FullName = fullName,
            Email = user.Email ?? string.Empty,
            Initials = user.Initials ?? fullName[..1],
            JobTitle = user.JobTitle,
            Department = user.Department,
            Phone = user.Phone,
            DefaultChargeRate = user.DefaultChargeRate,
            WeeklyBudgetHours = user.WeeklyBudgetHours,
            WeeklyBudgetAmount = user.WeeklyBudgetAmount,
            IsActive = user.IsActive,
            MustChangePassword = user.MustChangePassword,
            CreatedAt = user.CreatedAt,
            Roles = roles.ToList(),
            TotalTimesheetEntries = timesheetStats?.Total ?? 0,
            PendingTimesheetEntries = timesheetStats?.Pending ?? 0,
            TotalBilledHours = (timesheetStats?.TotalMinutes ?? 0) / 60m,
            ActiveCases = activeCases,
            OpenTasks = openTasks,
            TimesheetByCases = timesheetByCases
        };

        ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
        return View(vm);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new CreateUserViewModel
        {
            AvailableRoles = await GetRoleSelectListAsync()
        };
        ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.AvailableRoles = await GetRoleSelectListAsync();
            ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
            return View(vm);
        }

        var existing = await _userManager.FindByEmailAsync(vm.Email);
        if (existing != null)
        {
            ModelState.AddModelError("Email",
                "A user with this email address already exists.");
            vm.AvailableRoles = await GetRoleSelectListAsync();
            ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
            return View(vm);
        }

        var initials = string.IsNullOrWhiteSpace(vm.Initials)
            ? (vm.FirstName[..1] + (vm.LastName.Length > 0 ? vm.LastName[..1] : "")).ToUpper()
            : vm.Initials.ToUpper();

        var user = new ApplicationUser
        {
            UserName = vm.Email.Trim().ToLower(),
            NormalizedUserName = vm.Email.Trim().ToUpper(),
            Email = vm.Email.Trim().ToLower(),
            NormalizedEmail = vm.Email.Trim().ToUpper(),
            EmailConfirmed = true,
            FirstName = vm.FirstName.Trim(),
            LastName = vm.LastName.Trim(),
            Initials = initials,
            JobTitle = vm.JobTitle,
            Department = vm.Department,
            Phone = vm.Phone,
            DefaultChargeRate = vm.DefaultChargeRate,
            WeeklyBudgetHours = vm.WeeklyBudgetHours,
            WeeklyBudgetAmount = vm.WeeklyBudgetAmount,
            IsActive = true,
            MustChangePassword = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString()
        };

        var result = await _userManager.CreateAsync(user, vm.TemporaryPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            vm.AvailableRoles = await GetRoleSelectListAsync();
            ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
            return View(vm);
        }

        await _userManager.AddToRoleAsync(user, vm.Role);

        await LogAsync(SystemModule.UserManagement, EventType.Success,
            $"User created: {user.FirstName} {user.LastName} ({vm.Role})",
            user.Id, "User");

        TempData["Success"] =
            $"User '{user.FirstName} {user.LastName}' created. " +
            "They will be prompted to change their password on first login.";

        return RedirectToAction(nameof(Detail), new { id = user.Id });
    }

    // ── EDIT ──────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null || user.IsDeleted) return NotFound();

        var roles = await _userManager.GetRolesAsync(user);

        var vm = new EditUserViewModel
        {
            Id = user.Id,
            FirstName = user.FirstName ?? string.Empty,
            LastName = user.LastName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            Initials = user.Initials ?? string.Empty,
            JobTitle = user.JobTitle,
            Department = user.Department,
            Phone = user.Phone,
            DefaultChargeRate = user.DefaultChargeRate,
            WeeklyBudgetHours = user.WeeklyBudgetHours,
            WeeklyBudgetAmount = user.WeeklyBudgetAmount,
            Role = roles.FirstOrDefault() ?? string.Empty,
            IsActive = user.IsActive,
            AvailableRoles = await GetRoleSelectListAsync()
        };

        ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, EditUserViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.AvailableRoles = await GetRoleSelectListAsync();
            ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
            return View(vm);
        }

        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null || user.IsDeleted) return NotFound();

        var emailOwner = await _userManager.FindByEmailAsync(vm.Email);
        if (emailOwner != null && emailOwner.Id != id)
        {
            ModelState.AddModelError("Email", "This email address is already in use.");
            vm.AvailableRoles = await GetRoleSelectListAsync();
            ViewBag.IsLawFirm = _tenant.OrgType == OrgType.LawFirm;
            return View(vm);
        }

        var initials = string.IsNullOrWhiteSpace(vm.Initials)
            ? (vm.FirstName[..1] + (vm.LastName.Length > 0 ? vm.LastName[..1] : "")).ToUpper()
            : vm.Initials.ToUpper();

        user.FirstName = vm.FirstName.Trim();
        user.LastName = vm.LastName.Trim();
        user.UserName = vm.Email.Trim().ToLower();
        user.Email = vm.Email.Trim().ToLower();
        user.NormalizedEmail = vm.Email.Trim().ToUpper();
        user.NormalizedUserName = vm.Email.Trim().ToUpper();
        user.Initials = initials;
        user.JobTitle = vm.JobTitle;
        user.Department = vm.Department;
        user.Phone = vm.Phone;
        user.DefaultChargeRate = vm.DefaultChargeRate;
        user.WeeklyBudgetHours = vm.WeeklyBudgetHours;
        user.WeeklyBudgetAmount = vm.WeeklyBudgetAmount;
        user.IsActive = vm.IsActive;

        await _userManager.UpdateAsync(user);

        // Update role
        var currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, vm.Role);

        await LogAsync(SystemModule.UserManagement, EventType.Success,
            $"User updated: {user.FirstName} {user.LastName}", id, "User");

        TempData["Success"] = $"'{user.FirstName} {user.LastName}' updated successfully.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── TOGGLE ACTIVE ─────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(Guid id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null || user.IsDeleted) return NotFound();

        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        if (user.Id == currentUserId)
        {
            TempData["Error"] = "You cannot deactivate your own account.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        user.IsActive = !user.IsActive;
        await _userManager.UpdateAsync(user);

        var fullName = $"{user.FirstName} {user.LastName}".Trim();
        await LogAsync(SystemModule.UserManagement, EventType.Success,
            $"User {(user.IsActive ? "activated" : "deactivated")}: {fullName}",
            id, "User");

        TempData["Success"] = user.IsActive
            ? $"'{fullName}' has been activated."
            : $"'{fullName}' has been deactivated.";

        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── RESET PASSWORD ────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> ResetPassword(Guid id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null || user.IsDeleted) return NotFound();

        return View(new ResetPasswordViewModel
        {
            UserId = id,
            UserName = $"{user.FirstName} {user.LastName}".Trim(),
            MustChangeOnLogin = true
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _userManager.FindByIdAsync(vm.UserId.ToString());
        if (user == null || user.IsDeleted) return NotFound();

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, vm.NewPassword);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(vm);
        }

        user.MustChangePassword = vm.MustChangeOnLogin;
        await _userManager.UpdateAsync(user);

        await LogAsync(SystemModule.UserManagement, EventType.Success,
            $"Password reset for: {user.FirstName} {user.LastName}",
            vm.UserId, "User");

        TempData["Success"] =
            $"Password reset for '{user.FirstName} {user.LastName}' successfully.";

        return RedirectToAction(nameof(Detail), new { id = vm.UserId });
    }

    // ── CHANGE OWN PASSWORD ───────────────────────────────────────────────────
    [HttpGet]
    [AllowAnonymous]
    [Authorize]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    [AllowAnonymous]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return RedirectToAction("Login", "Account");

        var result = await _userManager.ChangePasswordAsync(
            user, vm.CurrentPassword, vm.NewPassword);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(vm);
        }

        user.MustChangePassword = false;
        await _userManager.UpdateAsync(user);
        await _userManager.UpdateSecurityStampAsync(user);

        await LogAsync(SystemModule.UserManagement, EventType.Success,
            "User changed own password", user.Id, "User");

        TempData["Success"] = "Password changed successfully.";
        return RedirectToAction("Index", "Dashboard");
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<List<SelectListItem>> GetRoleSelectListAsync()
    {
        return await _roleManager.Roles
            .OrderBy(r => r.Name)
            .Select(r => new SelectListItem
            {
                Value = r.Name,
                Text = r.Name
            }).ToListAsync();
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
