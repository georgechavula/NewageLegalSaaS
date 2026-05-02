using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;
using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Clients;

namespace NewageLegal.Web.Controllers;

[Authorize]
public class ClientsController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenant;

    public ClientsController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager,
        ITenantContext tenant)
    {
        _db = db;
        _userManager = userManager;
        _tenant = tenant;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(string? search, string? type, string? status)
    {
        var query = _db.Clients
            .Where(c => !c.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c =>
                c.DisplayName.Contains(search) ||
                c.Email.Contains(search) ||
                (c.Phone != null && c.Phone.Contains(search)));

        // LegalAidNGO only has individuals — skip type filter
        if (_tenant.OrgType != OrgType.LegalAidNGO &&
            !string.IsNullOrWhiteSpace(type) &&
            Enum.TryParse<ClientType>(type, out var clientType))
            query = query.Where(c => c.ClientType == clientType);

        if (status == "active")
            query = query.Where(c => c.IsActive);
        else if (status == "inactive")
            query = query.Where(c => !c.IsActive);

        var clients = await query
            .OrderBy(c => c.DisplayName)
            .Select(c => new ClientListViewModel
            {
                Id = c.Id,
                DisplayName = c.DisplayName,
                ClientType = c.ClientType.ToString(),
                Email = c.Email,
                Phone = c.Phone,
                IsActive = c.IsActive,
                CreatedAt = c.CreatedAt,
                ActiveCaseCount = c.Cases.Count(ca =>
                    !ca.IsDeleted &&
                    ca.CaseStatus.Name != "Closed" &&
                    ca.CaseStatus.Name != "Archived")
            })
            .ToListAsync();

        ViewBag.Search = search;
        ViewBag.Type = type;
        ViewBag.Status = status;
        ViewBag.TotalCount = clients.Count;
        ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;

        return View(clients);
    }

    // ── DETAIL ────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Detail(Guid id)
    {
        var client = await _db.Clients
            .Include(c => c.Contacts.Where(cc => !cc.IsDeleted))
            .Include(c => c.Cases.Where(ca => !ca.IsDeleted))
                .ThenInclude(ca => ca.CaseStatus)
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

        if (client == null) return NotFound();

        var vm = new ClientDetailViewModel
        {
            Id = client.Id,
            DisplayName = client.DisplayName,
            ClientType = client.ClientType,
            FirstName = client.FirstName,
            LastName = client.LastName,
            CompanyName = client.CompanyName,
            RegistrationNumber = client.RegistrationNumber,
            TaxNumber = client.TaxNumber,
            Email = client.Email,
            Phone = client.Phone,
            AlternatePhone = client.AlternatePhone,
            PhysicalAddress = client.PhysicalAddress,
            PostalAddress = client.PostalAddress,
            Notes = client.Notes,
            IsActive = client.IsActive,
            CreatedAt = client.CreatedAt,
            Contacts = client.Contacts
                .Select(cc => new ClientContactViewModel
                {
                    Id = cc.Id,
                    FullName = cc.FullName,
                    Role = cc.Role,
                    Email = cc.Email,
                    Phone = cc.Phone,
                    IsPrimary = cc.IsPrimary
                })
                .OrderByDescending(cc => cc.IsPrimary)
                .ToList(),
            Cases = client.Cases
                .Select(ca => new ClientCaseViewModel
                {
                    Id = ca.Id,
                    CaseNumber = ca.CaseNumber,
                    Title = ca.Title,
                    Status = ca.CaseStatus.Name,
                    StatusColor = ca.CaseStatus.ColorHex,
                    BillingType = ca.BillingType.ToString(),
                    OpenedDate = ca.OpenedDate
                })
                .OrderByDescending(ca => ca.OpenedDate)
                .ToList()
        };

        ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
        return View(vm);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [HttpGet]
    public IActionResult Create()
    {
        var vm = new ClientFormViewModel();

        // NGO always creates individuals
        if (_tenant.OrgType == OrgType.LegalAidNGO)
            vm.ClientType = ClientType.Individual;

        ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClientFormViewModel vm)
    {
        // Force individual for NGO regardless of what was posted
        if (_tenant.OrgType == OrgType.LegalAidNGO)
            vm.ClientType = ClientType.Individual;

        // Conditional validation
        if (vm.ClientType == ClientType.Individual && string.IsNullOrWhiteSpace(vm.FirstName))
            ModelState.AddModelError(nameof(vm.FirstName), "First name is required for individual clients.");

        if (vm.ClientType == ClientType.Company && string.IsNullOrWhiteSpace(vm.CompanyName))
            ModelState.AddModelError(nameof(vm.CompanyName), "Company name is required.");

        if (!ModelState.IsValid)
        {
            ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
            return View(vm);
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        var client = new Client
        {
            ClientType = vm.ClientType,
            FirstName = vm.FirstName,
            LastName = vm.LastName,
            CompanyName = vm.CompanyName,
            RegistrationNumber = vm.RegistrationNumber,
            TaxNumber = vm.TaxNumber,
            Email = vm.Email,
            Phone = vm.Phone,
            AlternatePhone = vm.AlternatePhone,
            PhysicalAddress = vm.PhysicalAddress,
            PostalAddress = vm.PostalAddress,
            Notes = vm.Notes,
            IsActive = vm.IsActive,
            CreatedByUserId = userId,
            UpdatedByUserId = userId,
            DisplayName = BuildDisplayName(vm)
        };

        _db.Clients.Add(client);
        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Clients, EventType.Success,
            $"Client created: {client.DisplayName}", client.Id, "Client");

        TempData["Success"] = $"Client '{client.DisplayName}' created successfully.";
        return RedirectToAction(nameof(Detail), new { id = client.Id });
    }

    // ── EDIT ──────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

        if (client == null) return NotFound();

        var vm = new ClientFormViewModel
        {
            Id = client.Id,
            ClientType = client.ClientType,
            FirstName = client.FirstName,
            LastName = client.LastName,
            CompanyName = client.CompanyName,
            RegistrationNumber = client.RegistrationNumber,
            TaxNumber = client.TaxNumber,
            Email = client.Email,
            Phone = client.Phone,
            AlternatePhone = client.AlternatePhone,
            PhysicalAddress = client.PhysicalAddress,
            PostalAddress = client.PostalAddress,
            Notes = client.Notes,
            IsActive = client.IsActive
        };

        ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, ClientFormViewModel vm)
    {
        if (_tenant.OrgType == OrgType.LegalAidNGO)
            vm.ClientType = ClientType.Individual;

        if (vm.ClientType == ClientType.Individual && string.IsNullOrWhiteSpace(vm.FirstName))
            ModelState.AddModelError(nameof(vm.FirstName), "First name is required.");

        if (vm.ClientType == ClientType.Company && string.IsNullOrWhiteSpace(vm.CompanyName))
            ModelState.AddModelError(nameof(vm.CompanyName), "Company name is required.");

        if (!ModelState.IsValid)
        {
            ViewBag.IsNGO = _tenant.OrgType == OrgType.LegalAidNGO;
            return View(vm);
        }

        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

        if (client == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        client.ClientType = vm.ClientType;
        client.FirstName = vm.FirstName;
        client.LastName = vm.LastName;
        client.CompanyName = vm.CompanyName;
        client.RegistrationNumber = vm.RegistrationNumber;
        client.TaxNumber = vm.TaxNumber;
        client.Email = vm.Email;
        client.Phone = vm.Phone;
        client.AlternatePhone = vm.AlternatePhone;
        client.PhysicalAddress = vm.PhysicalAddress;
        client.PostalAddress = vm.PostalAddress;
        client.Notes = vm.Notes;
        client.IsActive = vm.IsActive;
        client.DisplayName = BuildDisplayName(vm);
        client.UpdatedAt = DateTime.UtcNow;
        client.UpdatedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Clients, EventType.Success,
            $"Client updated: {client.DisplayName}", client.Id, "Client");

        TempData["Success"] = $"Client '{client.DisplayName}' updated successfully.";
        return RedirectToAction(nameof(Detail), new { id = client.Id });
    }

    // ── DELETE (soft) ─────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager,Director")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

        if (client == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        client.IsDeleted = true;
        client.DeletedAt = DateTime.UtcNow;
        client.DeletedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Clients, EventType.Success,
            $"Client deleted: {client.DisplayName}", id, "Client");

        TempData["Success"] = $"Client '{client.DisplayName}' has been removed.";
        return RedirectToAction(nameof(Index));
    }

    // ── ADD CONTACT ───────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddContact(Guid clientId, string fullName,
        string? role, string? email, string? phone, bool isPrimary)
    {
        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.Id == clientId && !c.IsDeleted);

        if (client == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        if (isPrimary)
        {
            var existing = await _db.ClientContacts
                .Where(cc => cc.ClientId == clientId && cc.IsPrimary)
                .ToListAsync();
            existing.ForEach(cc => cc.IsPrimary = false);
        }

        _db.ClientContacts.Add(new ClientContact
        {
            ClientId = clientId,
            FullName = fullName,
            Role = role,
            Email = email,
            Phone = phone,
            IsPrimary = isPrimary,
            CreatedByUserId = userId
        });

        await _db.SaveChangesAsync();

        TempData["Success"] = "Contact added successfully.";
        return RedirectToAction(nameof(Detail), new { id = clientId });
    }

    // ── DELETE CONTACT ────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteContact(Guid id, Guid clientId)
    {
        var contact = await _db.ClientContacts
            .FirstOrDefaultAsync(cc => cc.Id == id);

        if (contact != null)
        {
            contact.IsDeleted = true;
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Detail), new { id = clientId });
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private static string BuildDisplayName(ClientFormViewModel vm)
    {
        if (vm.ClientType == ClientType.Company)
            return vm.CompanyName ?? string.Empty;

        var name = $"{vm.LastName}, {vm.FirstName}".Trim(',').Trim();
        return string.IsNullOrWhiteSpace(name) ? vm.FirstName ?? string.Empty : name;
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
