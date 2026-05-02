using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;
using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Core.Models.Timesheets;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Cases;

namespace NewageLegal.Web.Controllers;

[Authorize]
public class CasesController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenant;

    public CasesController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager,
        ITenantContext tenant)
    {
        _db = db;
        _userManager = userManager;
        _tenant = tenant;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(
        string? search, string? status, string? billing,
        int? practiceArea, string? myCases)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var query = _db.Cases
            .Include(c => c.Client)
            .Include(c => c.CaseStatus)
            .Include(c => c.PracticeArea)
            .Where(c => !c.IsDeleted)
            .AsQueryable();

        // Confidential: only visible to team members unless SuperAdmin/Partner
        if (!User.IsInRole("SuperAdmin") && !User.IsInRole("Partner") &&
            !User.IsInRole("Director"))
        {
            query = query.Where(c => !c.IsConfidential ||
                c.TeamMembers.Any(m => m.UserId == currentUserId && m.IsActive));
        }

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c =>
                c.Title.Contains(search) ||
                c.CaseNumber.Contains(search) ||
                c.Client.DisplayName.Contains(search));

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.CaseStatus.Name == status);

        if (_tenant.OrgType != OrgType.LegalAidNGO &&
            !string.IsNullOrWhiteSpace(billing) &&
            Enum.TryParse<BillingType>(billing, out var billingType))
            query = query.Where(c => c.BillingType == billingType);

        if (practiceArea.HasValue)
            query = query.Where(c => c.PracticeAreaId == practiceArea);

        if (myCases == "true")
            query = query.Where(c =>
                c.TeamMembers.Any(m => m.UserId == currentUserId && m.IsActive));

        var cases = await query
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new CaseListViewModel
            {
                Id = c.Id,
                CaseNumber = c.CaseNumber,
                Title = c.Title,
                ClientName = c.Client.DisplayName,
                ClientId = c.ClientId,
                PracticeArea = c.PracticeArea.Name,
                Status = c.CaseStatus.Name,
                StatusColor = c.CaseStatus.ColorHex,
                BillingType = c.BillingType.ToString(),
                OpenedDate = c.OpenedDate,
                IsConfidential = c.IsConfidential,
                TeamMemberCount = c.TeamMembers.Count(m => m.IsActive),
                OpenTaskCount = c.Tasks.Count(t =>
                    !t.IsDeleted && !t.TaskStatus.IsCompletedState)
            })
            .ToListAsync();

        ViewBag.Statuses = await _db.CaseStatuses.OrderBy(s => s.SortOrder).ToListAsync();
        ViewBag.PracticeAreas = await _db.PracticeAreas.Where(p => p.IsActive)
            .OrderBy(p => p.Name).ToListAsync();
        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.Billing = billing;
        ViewBag.PracticeArea = practiceArea;
        ViewBag.MyCases = myCases;
        ViewBag.TotalCount = cases.Count;
        ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;

        return View(cases);
    }

    // ── DETAIL ────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Detail(Guid id)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var c = await _db.Cases
            .Include(c => c.Client)
            .Include(c => c.CaseStatus)
            .Include(c => c.PracticeArea)
            .Include(c => c.TeamMembers.Where(m => m.IsActive))
                .ThenInclude(m => m.User)
            .Include(c => c.Tasks.Where(t => !t.IsDeleted))
                .ThenInclude(t => t.TaskStatus)
            .Include(c => c.Tasks.Where(t => !t.IsDeleted))
                .ThenInclude(t => t.TaskPriority)
            .Include(c => c.TimesheetEntries.Where(t => !t.IsDeleted))
            .Include(c => c.Invoices.Where(i => !i.IsDeleted))
                .ThenInclude(i => i.Payments)
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

        if (c == null) return NotFound();

        // Confidential check
        var isOnTeam = c.TeamMembers.Any(m => m.UserId == currentUserId);
        if (c.IsConfidential && !isOnTeam &&
            !User.IsInRole("SuperAdmin") && !User.IsInRole("Partner") &&
            !User.IsInRole("Director"))
            return Forbid();

        var isNGO = _tenant.OrgType == OrgType.LegalAidNGO;

        // Timesheet summary
        var timesheetSummary = c.TimesheetEntries
            .GroupBy(t => t.UserId)
            .Select(g =>
            {
                var member = c.TeamMembers.FirstOrDefault(m => m.UserId == g.Key);
                var fullName = member?.User != null
                    ? $"{member.User.FirstName} {member.User.LastName}".Trim()
                    : "Unknown";
                return new CaseTimesheetSummaryViewModel
                {
                    UserId = g.Key,
                    UserName = fullName,
                    TotalMinutes = g.Sum(t => t.DurationMinutes),
                    ApprovedMinutes = g.Where(t =>
                        t.ApprovalStatus == ApprovalStatus.Approved)
                        .Sum(t => t.DurationMinutes),
                    BilledMinutes = g.Where(t => t.IsIncludedOnInvoice)
                        .Sum(t => t.DurationMinutes),
                    TotalAmount = g.Sum(t => t.GrossAmount)
                };
            }).ToList();

        var totalBilled = c.Invoices.Sum(i => i.TotalAmount);
        var totalPaid = c.Invoices.Sum(i => i.AmountPaid);

        var vm = new CaseDetailViewModel
        {
            Id = c.Id,
            CaseNumber = c.CaseNumber,
            Title = c.Title,
            Description = c.Description,
            ClientId = c.ClientId,
            ClientName = c.Client.DisplayName,
            PracticeArea = c.PracticeArea.Name,
            Status = c.CaseStatus.Name,
            StatusColor = c.CaseStatus.ColorHex,
            BillingType = c.BillingType,
            FixedContractAmount = c.FixedContractAmount,
            ContractCurrency = c.ContractCurrency,
            OpenedDate = c.OpenedDate,
            ClosedDate = c.ClosedDate,
            CourtReference = c.CourtReference,
            OpposingParty = c.OpposingParty,
            OpposingCounsel = c.OpposingCounsel,
            IsConfidential = c.IsConfidential,
            Notes = c.Notes,
            CreatedAt = c.CreatedAt,
            TeamMembers = c.TeamMembers.Select(m => new CaseTeamMemberViewModel
            {
                Id = m.Id,
                UserId = m.UserId,
                FullName = $"{m.User.FirstName} {m.User.LastName}".Trim(),
                Initials = GetInitials(m.User.FirstName, m.User.LastName),
                CaseRole = m.CaseRole.ToString(),
                EffectiveChargeRate = m.EffectiveChargeRate,
                CanApproveTime = m.CanApproveTime,
                IsActive = m.IsActive
            }).ToList(),
            RecentTasks = c.Tasks
                .OrderByDescending(t => t.CreatedAt)
                .Take(5)
                .Select(t => new CaseTaskViewModel
                {
                    Id = t.Id,
                    Title = t.Title,
                    Status = t.TaskStatus.Name,
                    StatusColor = t.TaskStatus.ColorHex,
                    Priority = t.TaskPriority.Name,
                    PriorityColor = t.TaskPriority.ColorHex,
                    DueDate = t.DueDate,
                    IsOverdue = t.DueDate.HasValue &&
                        t.DueDate.Value < DateTime.UtcNow &&
                        !t.TaskStatus.IsCompletedState
                }).ToList(),
            TimesheetSummary = timesheetSummary,
            Financial = new CaseFinancialSummaryViewModel
            {
                TotalTimeValue = c.TimesheetEntries.Sum(t => t.GrossAmount),
                ApprovedTimeValue = c.TimesheetEntries
                    .Where(t => t.ApprovalStatus == ApprovalStatus.Approved)
                    .Sum(t => t.GrossAmount),
                BilledAmount = totalBilled,
                PaidAmount = totalPaid,
                OutstandingAmount = totalBilled - totalPaid,
                FixedContractAmount = c.FixedContractAmount
            }
        };

        vm.Disbursements = await _db.Disbursements
            .Where(d => d.CaseId == id && !d.IsDeleted)
            .OrderByDescending(d => d.IncurredDate)
            .Take(5)
            .Select(d => new CaseDisbursementSummaryViewModel
            {
                Id = d.Id,
                IncurredDate = d.IncurredDate,
                Description = d.Description,
                Category = d.Category,
                Amount = d.Amount,
                IsBillable = d.IsBillable,
                IsIncludedOnInvoice = d.IsIncludedOnInvoice
            }).ToListAsync();

        vm.TotalDisbursements = await _db.Disbursements
            .Where(d => d.CaseId == id && !d.IsDeleted)
            .SumAsync(d => d.Amount);

        vm.UnbilledDisbursements = await _db.Disbursements
            .Where(d => d.CaseId == id && !d.IsDeleted
                && d.IsBillable && !d.IsIncludedOnInvoice)
            .SumAsync(d => d.Amount);

        // Available users for Add Team Member modal
        var existingUserIds = vm.TeamMembers.Select(m => m.UserId).ToList();
        ViewBag.AvailableUsers = await _db.Users
            .Where(u => u.IsActive && !u.IsDeleted && !existingUserIds.Contains(u.Id))
            .OrderBy(u => u.FirstName)
            .Select(u => new SelectListItem
            {
                Value = u.Id.ToString(),
                Text = u.FirstName + " " + u.LastName
            }).ToListAsync();

        ViewBag.IsNGO = isNGO;
        return View(vm);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Create(Guid? clientId)
    {
        var vm = await BuildFormViewModelAsync();
        if (clientId.HasValue)
            vm.ClientId = clientId.Value;
        ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CaseFormViewModel vm)
    {
        if (_tenant.OrgType == OrgType.LegalAidNGO)
            vm.BillingType = BillingType.NoBilling;

        if (!ModelState.IsValid)
        {
            vm = await BuildFormViewModelAsync(vm);
            ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
            return View(vm);
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        var caseNumber = await GenerateCaseNumberAsync();

        var newCase = new Case
        {
            CaseNumber = caseNumber,
            Title = vm.Title,
            Description = vm.Description,
            ClientId = vm.ClientId,
            PracticeAreaId = vm.PracticeAreaId,
            CaseStatusId = vm.CaseStatusId,
            BillingType = vm.BillingType,
            FixedContractAmount = vm.BillingType == BillingType.FixedContract
                ? vm.FixedContractAmount : null,
            ContractCurrency = vm.ContractCurrency,
            OpenedDate = vm.OpenedDate,
            CourtReference = vm.CourtReference,
            OpposingParty = vm.OpposingParty,
            OpposingCounsel = vm.OpposingCounsel,
            IsConfidential = vm.IsConfidential,
            Notes = vm.Notes,
            CreatedByUserId = userId,
            UpdatedByUserId = userId
        };

        _db.Cases.Add(newCase);
        await _db.SaveChangesAsync();

        // Auto-add creator as Partner/Director
        var currentUser = await _userManager.GetUserAsync(User);
        _db.CaseTeamMembers.Add(new CaseTeamMember
        {
            CaseId = newCase.Id,
            UserId = userId,
            CaseRole = CaseRole.Partner,
            EffectiveChargeRate = currentUser?.DefaultChargeRate ?? 0,
            CanApproveTime = true,
            AssignedByUserId = userId
        });
        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Cases, EventType.Success,
            $"Case created: {caseNumber} - {vm.Title}", newCase.Id, "Case");

        TempData["Success"] = $"Case {caseNumber} created successfully.";
        return RedirectToAction(nameof(Detail), new { id = newCase.Id });
    }

    // ── EDIT ──────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var c = await _db.Cases.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
        if (c == null) return NotFound();

        var vm = await BuildFormViewModelAsync();
        vm.Id = c.Id;
        vm.Title = c.Title;
        vm.Description = c.Description;
        vm.ClientId = c.ClientId;
        vm.PracticeAreaId = c.PracticeAreaId;
        vm.CaseStatusId = c.CaseStatusId;
        vm.BillingType = c.BillingType;
        vm.FixedContractAmount = c.FixedContractAmount;
        vm.ContractCurrency = c.ContractCurrency;
        vm.OpenedDate = c.OpenedDate;
        vm.CourtReference = c.CourtReference;
        vm.OpposingParty = c.OpposingParty;
        vm.OpposingCounsel = c.OpposingCounsel;
        vm.IsConfidential = c.IsConfidential;
        vm.Notes = c.Notes;

        ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, CaseFormViewModel vm)
    {
        if (_tenant.OrgType == OrgType.LegalAidNGO)
            vm.BillingType = BillingType.NoBilling;

        if (!ModelState.IsValid)
        {
            vm = await BuildFormViewModelAsync(vm);
            ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
            return View(vm);
        }

        var c = await _db.Cases.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
        if (c == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        c.Title = vm.Title;
        c.Description = vm.Description;
        c.ClientId = vm.ClientId;
        c.PracticeAreaId = vm.PracticeAreaId;
        c.CaseStatusId = vm.CaseStatusId;
        c.BillingType = vm.BillingType;
        c.FixedContractAmount = vm.BillingType == BillingType.FixedContract
            ? vm.FixedContractAmount : null;
        c.ContractCurrency = vm.ContractCurrency;
        c.OpenedDate = vm.OpenedDate;
        c.CourtReference = vm.CourtReference;
        c.OpposingParty = vm.OpposingParty;
        c.OpposingCounsel = vm.OpposingCounsel;
        c.IsConfidential = vm.IsConfidential;
        c.Notes = vm.Notes;
        c.UpdatedAt = DateTime.UtcNow;
        c.UpdatedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Cases, EventType.Success,
            $"Case updated: {c.CaseNumber}", id, "Case");

        TempData["Success"] = "Case updated successfully.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── DELETE ────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Director")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var c = await _db.Cases.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
        if (c == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        c.IsDeleted = true;
        c.DeletedAt = DateTime.UtcNow;
        c.DeletedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Cases, EventType.Success,
            $"Case deleted: {c.CaseNumber}", id, "Case");

        TempData["Success"] = $"Case {c.CaseNumber} has been removed.";
        return RedirectToAction(nameof(Index));
    }

    // ── ADD TEAM MEMBER ───────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager,Director")]
    public async Task<IActionResult> AddTeamMember(AddTeamMemberViewModel vm)
    {
        var c = await _db.Cases.FirstOrDefaultAsync(c => c.Id == vm.CaseId && !c.IsDeleted);
        if (c == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        var existing = await _db.CaseTeamMembers
            .FirstOrDefaultAsync(m => m.CaseId == vm.CaseId && m.UserId == vm.UserId);

        if (existing != null)
        {
            existing.IsActive = true;
            existing.RemovedAt = null;
            existing.CaseRole = vm.CaseRole;
            existing.ChargeRateOverride = vm.ChargeRateOverride;
            existing.CanApproveTime = vm.CanApproveTime;
        }
        else
        {
            var user = await _userManager.FindByIdAsync(vm.UserId.ToString());
            var effectiveRate = vm.ChargeRateOverride ?? user?.DefaultChargeRate ?? 0;

            _db.CaseTeamMembers.Add(new CaseTeamMember
            {
                CaseId = vm.CaseId,
                UserId = vm.UserId,
                CaseRole = vm.CaseRole,
                ChargeRateOverride = vm.ChargeRateOverride,
                EffectiveChargeRate = effectiveRate,
                CanApproveTime = vm.CanApproveTime,
                AssignedByUserId = userId
            });
        }

        await _db.SaveChangesAsync();

        TempData["Success"] = "Team member added successfully.";
        return RedirectToAction(nameof(Detail), new { id = vm.CaseId });
    }

    // ── REMOVE TEAM MEMBER ────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager,Director")]
    public async Task<IActionResult> RemoveTeamMember(Guid id, Guid caseId)
    {
        var member = await _db.CaseTeamMembers.FindAsync(id);
        if (member != null)
        {
            member.IsActive = false;
            member.RemovedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Detail), new { id = caseId });
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<CaseFormViewModel> BuildFormViewModelAsync(
        CaseFormViewModel? existing = null)
    {
        var vm = existing ?? new CaseFormViewModel();

        vm.Clients = await _db.Clients
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.DisplayName)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.DisplayName
            }).ToListAsync();

        vm.PracticeAreas = await _db.PracticeAreas
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = p.Name
            }).ToListAsync();

        vm.CaseStatuses = await _db.CaseStatuses
            .OrderBy(s => s.SortOrder)
            .Select(s => new SelectListItem
            {
                Value = s.Id.ToString(),
                Text = s.Name
            }).ToListAsync();

        if (existing == null)
        {
            var defaultStatus = await _db.CaseStatuses
                .FirstOrDefaultAsync(s => s.IsDefault);
            if (defaultStatus != null)
                vm.CaseStatusId = defaultStatus.Id;
        }

        return vm;
    }

    private async Task<string> GenerateCaseNumberAsync()
    {
        // Build prefix from tenant name initials e.g. "Excellence Law Partners" → "ELP"
        var tenantName = _tenant.TenantName;
        var words = tenantName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var prefix = words.Length >= 2
            ? string.Concat(words.Select(w => w[0])).ToUpper()
            : tenantName.Length >= 3
                ? tenantName[..3].ToUpper()
                : tenantName.ToUpper();

        var year = DateTime.UtcNow.Year;
        var count = await _db.Cases.CountAsync(c => c.CreatedAt.Year == year);
        return $"{prefix}-{year}-{(count + 1):D4}";
    }

    private static string GetInitials(string? firstName, string? lastName)
    {
        var f = string.IsNullOrEmpty(firstName) ? "" : firstName[0].ToString();
        var l = string.IsNullOrEmpty(lastName) ? "" : lastName[0].ToString();
        return (f + l).ToUpper();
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
