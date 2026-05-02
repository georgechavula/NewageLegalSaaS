using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Disbursements;

namespace NewageLegal.Web.Controllers;

[Authorize]
public class DisbursementsController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public DisbursementsController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(
        Guid? caseId, Guid? clientId, string? billed,
        string? from, string? to)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var isManager = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Manager") || User.IsInRole("Accounts");

        var query = _db.Disbursements
            .Include(d => d.Case).ThenInclude(c => c.Client)
            .Include(d => d.CreatedBy)
            .Where(d => !d.IsDeleted)
            .AsQueryable();

        if (!isManager)
            query = query.Where(d =>
                d.Case.TeamMembers.Any(m =>
                    m.UserId == currentUserId && m.IsActive));

        if (caseId.HasValue)
            query = query.Where(d => d.CaseId == caseId);

        if (clientId.HasValue)
            query = query.Where(d => d.Case.ClientId == clientId);

        if (billed == "yes")
            query = query.Where(d => d.IsIncludedOnInvoice);
        else if (billed == "no")
            query = query.Where(d => !d.IsIncludedOnInvoice);

        if (!string.IsNullOrWhiteSpace(from) &&
            DateOnly.TryParse(from, out var fromDate))
            query = query.Where(d => d.IncurredDate >= fromDate);

        if (!string.IsNullOrWhiteSpace(to) &&
            DateOnly.TryParse(to, out var toDate))
            query = query.Where(d => d.IncurredDate <= toDate);

        var disbursements = await query
            .OrderByDescending(d => d.IncurredDate)
            .ThenByDescending(d => d.CreatedAt)
            .Select(d => new DisbursementListViewModel
            {
                Id = d.Id,
                CaseId = d.CaseId,
                CaseNumber = d.Case.CaseNumber,
                CaseTitle = d.Case.Title,
                ClientName = d.Case.Client.DisplayName,
                IncurredDate = d.IncurredDate,
                Description = d.Description,
                Category = d.Category,
                Amount = d.Amount,
                IsBillable = d.IsBillable,
                IsIncludedOnInvoice = d.IsIncludedOnInvoice,
                RecordedBy = d.CreatedBy.FirstName + " " + d.CreatedBy.LastName,
                CreatedAt = d.CreatedAt
            })
            .ToListAsync();

        ViewBag.TotalAmount = disbursements.Sum(d => d.Amount);
        ViewBag.UnbilledAmount = disbursements
            .Where(d => d.IsBillable && !d.IsIncludedOnInvoice)
            .Sum(d => d.Amount);
        ViewBag.TotalCount = disbursements.Count;
        ViewBag.CaseId = caseId;
        ViewBag.ClientId = clientId;
        ViewBag.Billed = billed;
        ViewBag.From = from;
        ViewBag.To = to;

        if (caseId.HasValue)
        {
            var c = await _db.Cases.FindAsync(caseId.Value);
            ViewBag.CaseName = c != null ? c.CaseNumber + " — " + c.Title : null;
        }

        ViewBag.Cases = await _db.Cases
            .Where(c => !c.IsDeleted)
            .OrderBy(c => c.CaseNumber)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.CaseNumber + " — " + c.Title
            }).ToListAsync();

        ViewBag.Clients = await _db.Clients
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.DisplayName)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.DisplayName
            }).ToListAsync();

        return View(disbursements);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Create(Guid? caseId)
    {
        var vm = new DisbursementFormViewModel
        {
            Cases = await GetCaseSelectListAsync()
        };

        if (caseId.HasValue)
            vm.CaseId = caseId.Value;

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DisbursementFormViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.Cases = await GetCaseSelectListAsync();
            return View(vm);
        }

        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var disbursement = new Core.Models.Billing.Disbursement
        {
            CaseId = vm.CaseId,
            IncurredDate = vm.IncurredDate,
            Description = vm.Description.Trim(),
            Category = vm.Category,
            Amount = vm.Amount,
            IsBillable = vm.IsBillable,
            Notes = vm.Notes,
            IsIncludedOnInvoice = false,
            CreatedByUserId = currentUserId,
            UpdatedByUserId = currentUserId
        };

        _db.Disbursements.Add(disbursement);
        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Billing, EventType.Success,
            $"Disbursement recorded: {vm.Description} — MK {vm.Amount:N2}",
            disbursement.Id, "Disbursement");

        TempData["Success"] = "Disbursement recorded successfully.";
        return RedirectToAction(nameof(Index), new { caseId = vm.CaseId });
    }

    // ── EDIT ──────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var d = await _db.Disbursements
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (d == null) return NotFound();

        if (d.IsIncludedOnInvoice)
        {
            TempData["Error"] = "Cannot edit a disbursement that has been invoiced.";
            return RedirectToAction(nameof(Index), new { caseId = d.CaseId });
        }

        var vm = new DisbursementFormViewModel
        {
            Id = d.Id,
            CaseId = d.CaseId,
            IncurredDate = d.IncurredDate,
            Description = d.Description,
            Category = d.Category,
            Amount = d.Amount,
            IsBillable = d.IsBillable,
            Notes = d.Notes,
            Cases = await GetCaseSelectListAsync()
        };

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, DisbursementFormViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.Cases = await GetCaseSelectListAsync();
            return View(vm);
        }

        var d = await _db.Disbursements
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (d == null) return NotFound();

        if (d.IsIncludedOnInvoice)
        {
            TempData["Error"] = "Cannot edit a disbursement that has been invoiced.";
            return RedirectToAction(nameof(Index), new { caseId = d.CaseId });
        }

        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        d.IncurredDate = vm.IncurredDate;
        d.Description = vm.Description.Trim();
        d.Category = vm.Category;
        d.Amount = vm.Amount;
        d.IsBillable = vm.IsBillable;
        d.Notes = vm.Notes;
        d.UpdatedAt = DateTime.UtcNow;
        d.UpdatedByUserId = currentUserId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Billing, EventType.Success,
            $"Disbursement updated: {d.Description}", id, "Disbursement");

        TempData["Success"] = "Disbursement updated.";
        return RedirectToAction(nameof(Index), new { caseId = d.CaseId });
    }

    // ── DELETE ────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var d = await _db.Disbursements
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (d == null) return NotFound();

        if (d.IsIncludedOnInvoice)
        {
            TempData["Error"] = "Cannot delete a disbursement that has been invoiced.";
            return RedirectToAction(nameof(Index), new { caseId = d.CaseId });
        }

        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        d.IsDeleted = true;
        d.DeletedAt = DateTime.UtcNow;
        d.DeletedByUserId = currentUserId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Billing, EventType.Success,
            $"Disbursement deleted: {d.Description}", id, "Disbursement");

        TempData["Success"] = "Disbursement deleted.";
        return RedirectToAction(nameof(Index), new { caseId = d.CaseId });
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<List<SelectListItem>> GetCaseSelectListAsync()
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var isManager = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Manager");

        var query = _db.Cases.Where(c => !c.IsDeleted);

        if (!isManager)
            query = query.Where(c =>
                c.TeamMembers.Any(m =>
                    m.UserId == currentUserId && m.IsActive));

        var cases = await query
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new { c.Id, c.CaseNumber, c.Title })
            .ToListAsync();

        return cases.Select(c => new SelectListItem
        {
            Value = c.Id.ToString(),
            Text = c.CaseNumber + " — " + c.Title
        }).ToList();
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
