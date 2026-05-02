using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Core.Models.Timesheets;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.Services;
using NewageLegal.Web.ViewModels.Invoices;

namespace NewageLegal.Web.Controllers;

[Authorize(Roles = "SuperAdmin,Partner,Manager,Accounts")]
public class InvoicesController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IInvoicePdfService _pdf;

    public InvoicesController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager, IInvoicePdfService pdf)
    {
        _db = db;
        _userManager = userManager;
        _pdf = pdf;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(
        string? status, Guid? clientId, Guid? caseId,
        string? from, string? to, string? overdue)
    {
        var query = _db.Invoices
            .Include(i => i.Case)
            .Include(i => i.Client)
            .Where(i => !i.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<InvoiceStatus>(status, out var invoiceStatus))
            query = query.Where(i => i.Status == invoiceStatus);

        if (clientId.HasValue)
            query = query.Where(i => i.ClientId == clientId);

        if (caseId.HasValue)
            query = query.Where(i => i.CaseId == caseId);

        if (!string.IsNullOrWhiteSpace(from) &&
            DateOnly.TryParse(from, out var fromDate))
            query = query.Where(i => i.InvoiceDate >= fromDate);

        if (!string.IsNullOrWhiteSpace(to) &&
            DateOnly.TryParse(to, out var toDate))
            query = query.Where(i => i.InvoiceDate <= toDate);

        var today = DateOnly.FromDateTime(DateTime.Today);

        if (overdue == "true")
            query = query.Where(i =>
                i.DueDate.HasValue &&
                i.DueDate.Value < today &&
                i.Status != InvoiceStatus.Paid &&
                i.Status != InvoiceStatus.Voided);

        var invoices = await query
            .OrderByDescending(i => i.InvoiceDate)
            .Select(i => new InvoiceListViewModel
            {
                Id = i.Id,
                InvoiceNumber = i.InvoiceNumber,
                CaseId = i.CaseId,
                CaseNumber = i.Case.CaseNumber,
                CaseTitle = i.Case.Title,
                ClientId = i.ClientId,
                ClientName = i.Client.DisplayName,
                InvoiceDate = i.InvoiceDate,
                DueDate = i.DueDate,
                InvoiceType = i.InvoiceType,
                Status = i.Status,
                TotalAmount = i.TotalAmount,
                AmountPaid = i.AmountPaid,
                BalanceDue = i.BalanceDue,
                IsOverdue = i.DueDate.HasValue &&
                    i.DueDate.Value < today &&
                    i.Status != InvoiceStatus.Paid &&
                    i.Status != InvoiceStatus.Voided
            })
            .ToListAsync();

        ViewBag.Status = status;
        ViewBag.ClientId = clientId;
        ViewBag.CaseId = caseId;
        ViewBag.From = from;
        ViewBag.To = to;
        ViewBag.Overdue = overdue;
        ViewBag.TotalCount = invoices.Count;
        ViewBag.TotalOutstanding = invoices
            .Where(i => i.Status != InvoiceStatus.Voided)
            .Sum(i => i.BalanceDue);
        ViewBag.OverdueCount = invoices.Count(i => i.IsOverdue);

        ViewBag.Clients = await _db.Clients
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.DisplayName)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.DisplayName
            }).ToListAsync();

        return View(invoices);
    }

    // ── DETAIL ────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Detail(Guid id)
    {
        var invoice = await _db.Invoices
            .Include(i => i.Case)
            .Include(i => i.Client)
            .Include(i => i.Lines.OrderBy(l => l.SortOrder))
            .Include(i => i.Payments).ThenInclude(p => p.CreatedBy)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted);

        if (invoice == null) return NotFound();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var settings = await _db.TenantSettings.FirstOrDefaultAsync();

        var vm = new InvoiceDetailViewModel
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            CaseId = invoice.CaseId,
            CaseNumber = invoice.Case.CaseNumber,
            CaseTitle = invoice.Case.Title,
            ClientId = invoice.ClientId,
            ClientName = invoice.Client.DisplayName,
            ClientAddress = invoice.Client.PhysicalAddress,
            ClientEmail = invoice.Client.Email,
            InvoiceType = invoice.InvoiceType,
            Status = invoice.Status,
            InvoiceDate = invoice.InvoiceDate,
            DueDate = invoice.DueDate,
            Notes = invoice.Notes,
            InternalNotes = invoice.InternalNotes,
            SubTotal = invoice.SubTotal,
            TaxRate = invoice.TaxRate,
            TaxAmount = invoice.TaxAmount,
            TaxLabel = settings?.TaxLabel ?? "VAT",
            LevyRate = settings?.LevyRate ?? 0,
            LevyLabel = settings?.LevyLabel ?? "Levy",
            LevyEnabled = settings?.LevyEnabled ?? false,
            LevyAmount = invoice.Lines
                .Where(l => l.LineType == InvoiceLineType.Service &&
                    l.Description.StartsWith(settings?.LevyLabel ?? "Levy"))
                .Sum(l => l.LineTotal),
            TotalAmount = invoice.TotalAmount,
            AmountPaid = invoice.AmountPaid,
            BalanceDue = invoice.BalanceDue,
            Currency = invoice.Currency,
            IsOverdue = invoice.DueDate.HasValue &&
                invoice.DueDate.Value < today &&
                invoice.Status != InvoiceStatus.Paid &&
                invoice.Status != InvoiceStatus.Voided,
            SentAt = invoice.SentAt,
            VoidReason = invoice.VoidReason,
            CreatedAt = invoice.CreatedAt,
            Lines = invoice.Lines.Select(l => new InvoiceLineDetailViewModel
            {
                Id = l.Id,
                Description = l.Description,
                LineType = l.LineType,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                Discount = l.Discount,
                LineTotal = l.LineTotal,
                SortOrder = l.SortOrder,
                TimesheetFromDate = l.TimesheetFromDate,
                TimesheetToDate = l.TimesheetToDate
            }).ToList(),
            Payments = invoice.Payments
                .OrderByDescending(p => p.PaymentDate)
                .Select(p => new PaymentViewModel
                {
                    Id = p.Id,
                    PaymentDate = p.PaymentDate,
                    Amount = p.Amount,
                    PaymentMethod = p.PaymentMethod.ToString(),
                    Reference = p.Reference,
                    Notes = p.Notes,
                    RecordedBy = $"{p.CreatedBy.FirstName} {p.CreatedBy.LastName}".Trim()
                }).ToList()
        };

        return View(vm);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Create(Guid? caseId)
    {
        var settings = await _db.TenantSettings.FirstOrDefaultAsync();
        ViewBag.TaxRate = settings?.TaxRate ?? 0;
        ViewBag.TaxLabel = settings?.TaxLabel ?? "VAT";
        ViewBag.LevyRate = settings?.LevyRate ?? 0;
        ViewBag.LevyLabel = settings?.LevyLabel ?? "Levy";
        ViewBag.LevyEnabled = settings?.LevyEnabled ?? false;
        ViewBag.Services = await GetServiceSelectListAsync();

        var vm = new InvoiceFormViewModel
        {
            Cases = await GetCaseSelectListAsync()
        };

        if (caseId.HasValue)
        {
            vm.CaseId = caseId.Value;
            vm.Preview = await BuildPreviewAsync(caseId.Value);

            var c = await _db.Cases.FindAsync(caseId.Value);
            if (c != null)
            {
                vm.InvoiceType = c.BillingType == Core.Models.Core.BillingType.FixedContract
                    ? InvoiceType.FixedPartial
                    : InvoiceType.Hourly;
            }
        }

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(InvoiceFormViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.Cases = await GetCaseSelectListAsync();
            vm.Preview = await BuildPreviewAsync(vm.CaseId);
            ViewBag.Services = await GetServiceSelectListAsync();
            var s = await _db.TenantSettings.FirstOrDefaultAsync();
            ViewBag.TaxRate = s?.TaxRate ?? 0;
            ViewBag.TaxLabel = s?.TaxLabel ?? "VAT";
            ViewBag.LevyRate = s?.LevyRate ?? 0;
            ViewBag.LevyLabel = s?.LevyLabel ?? "Levy";
            ViewBag.LevyEnabled = s?.LevyEnabled ?? false;
            return View(vm);
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        var settings = await _db.TenantSettings.FirstOrDefaultAsync();

        var c = await _db.Cases
            .Include(ca => ca.Client)
            .FirstOrDefaultAsync(ca => ca.Id == vm.CaseId);

        if (c == null) return NotFound();

        var invoiceNumber = GenerateInvoiceNumber(settings);

        var invoice = new Invoice
        {
            InvoiceNumber = invoiceNumber,
            CaseId = vm.CaseId,
            ClientId = c.ClientId,
            InvoiceType = vm.InvoiceType,
            InvoiceDate = vm.InvoiceDate,
            DueDate = vm.DueDate,
            Notes = vm.Notes,
            InternalNotes = vm.InternalNotes,
            Status = InvoiceStatus.Draft,
            Currency = settings?.DefaultCurrency ?? "MWK",
            TaxRate = settings?.TaxRate ?? 0,
            CreatedByUserId = userId,
            UpdatedByUserId = userId
        };

        var lines = new List<InvoiceLine>();
        int sortOrder = 1;

        // ── Hourly: one line per approved unbilled timesheet entry ────────────
        if (vm.InvoiceType == InvoiceType.Hourly)
        {
            var entries = await _db.TimesheetEntries
                .Include(t => t.User)
                .Include(t => t.Activity)
                .Where(t => t.CaseId == vm.CaseId
                    && !t.IsDeleted
                    && t.ApprovalStatus == ApprovalStatus.Approved
                    && !t.IsIncludedOnInvoice)
                .OrderBy(t => t.WorkDate)
                .ThenBy(t => t.User.LastName)
                .ToListAsync();

            foreach (var entry in entries)
            {
                var hours = entry.DurationMinutes / 60m;
                var lineTotal = hours * entry.ChargeRateApplied;

                lines.Add(new InvoiceLine
                {
                    InvoiceId = invoice.Id,
                    LineType = InvoiceLineType.TimesheetBatch,
                    Description = $"{entry.WorkDate:dd MMM yyyy} — " +
                        $"{(entry.Activity?.Name ?? "Professional Services")} — " +
                        $"{entry.Description}",
                    Quantity = hours,
                    UnitPrice = entry.ChargeRateApplied,
                    Discount = 0,
                    LineTotal = lineTotal,
                    SortOrder = sortOrder++,
                    TimesheetFromDate = entry.WorkDate,
                    TimesheetToDate = entry.WorkDate
                });

                entry.IsIncludedOnInvoice = true;
                entry.InvoiceId = invoice.Id;
            }
        }

        // ── Fixed contract ────────────────────────────────────────────────────
        if (vm.InvoiceType == InvoiceType.FixedPartial &&
            vm.FixedBillingAmount.HasValue)
        {
            lines.Add(new InvoiceLine
            {
                InvoiceId = invoice.Id,
                LineType = InvoiceLineType.FixedFee,
                Description = $"Professional fees — {c.Title}",
                Quantity = 1,
                UnitPrice = vm.FixedBillingAmount.Value,
                Discount = 0,
                LineTotal = vm.FixedBillingAmount.Value,
                SortOrder = sortOrder++
            });
        }

        // ── Service lines ─────────────────────────────────────────────────────
        foreach (var sl in vm.ServiceLines.Where(s =>
            !string.IsNullOrWhiteSpace(s.Description) && s.UnitPrice > 0))
        {
            var lineTotal = (sl.Quantity * sl.UnitPrice) - sl.Discount;
            lines.Add(new InvoiceLine
            {
                InvoiceId = invoice.Id,
                LineType = InvoiceLineType.Service,
                ServiceId = sl.ServiceId,
                Description = sl.Description,
                Quantity = sl.Quantity,
                UnitPrice = sl.UnitPrice,
                Discount = sl.Discount,
                LineTotal = lineTotal,
                SortOrder = sortOrder++
            });
        }

        // ── Disbursements ─────────────────────────────────────────────────────
        if (vm.DisbursementIds.Any())
        {
            var disbursements = await _db.Disbursements
                .Where(d => vm.DisbursementIds.Contains(d.Id)
                    && !d.IsIncludedOnInvoice)
                .ToListAsync();

            foreach (var d in disbursements)
            {
                lines.Add(new InvoiceLine
                {
                    InvoiceId = invoice.Id,
                    LineType = InvoiceLineType.Disbursement,
                    Description = $"Disbursement — {d.Description} ({d.IncurredDate:dd MMM yyyy})",
                    Quantity = 1,
                    UnitPrice = d.Amount,
                    Discount = 0,
                    LineTotal = d.Amount,
                    SortOrder = sortOrder++
                });
                d.IsIncludedOnInvoice = true;
            }
        }

        // ── Levy ──────────────────────────────────────────────────────────────
        invoice.SubTotal = lines.Sum(l => l.LineTotal);

        if (settings?.LevyEnabled == true && settings.LevyRate > 0)
        {
            var levyAmount = invoice.SubTotal * (settings.LevyRate / 100m);
            lines.Add(new InvoiceLine
            {
                InvoiceId = invoice.Id,
                LineType = InvoiceLineType.Service,
                Description = $"{settings.LevyLabel} ({settings.LevyRate}%)",
                Quantity = 1,
                UnitPrice = levyAmount,
                Discount = 0,
                LineTotal = levyAmount,
                SortOrder = sortOrder++
            });
            invoice.SubTotal += levyAmount;
        }

        invoice.TaxAmount = invoice.SubTotal * (invoice.TaxRate / 100m);
        invoice.TotalAmount = invoice.SubTotal + invoice.TaxAmount;
        invoice.AmountPaid = 0;
        invoice.BalanceDue = invoice.TotalAmount;

        _db.Invoices.Add(invoice);
        lines.ForEach(l => l.InvoiceId = invoice.Id);
        _db.InvoiceLines.AddRange(lines);

        // Increment invoice number
        if (settings != null)
        {
            settings.InvoiceNextNumber++;
            settings.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();

        // Create InvoiceTimesheetLinks
        var savedTimesheetLines = await _db.InvoiceLines
            .Where(l => l.InvoiceId == invoice.Id &&
                l.LineType == InvoiceLineType.TimesheetBatch)
            .ToListAsync();

        var billedEntries = await _db.TimesheetEntries
            .Where(t => t.InvoiceId == invoice.Id)
            .ToListAsync();

        foreach (var entry in billedEntries)
        {
            var matchingLine = savedTimesheetLines
                .FirstOrDefault(l => l.Description.Contains(
                    entry.WorkDate.ToString("dd MMM yyyy")));

            if (matchingLine != null)
            {
                _db.InvoiceTimesheetLinks.Add(new InvoiceTimesheetLink
                {
                    InvoiceLineId = matchingLine.Id,
                    TimesheetEntryId = entry.Id
                });
            }
        }

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Billing, EventType.Success,
            $"Invoice created: {invoiceNumber}", invoice.Id, "Invoice");

        TempData["Success"] = $"Invoice {invoiceNumber} created successfully.";
        return RedirectToAction(nameof(Detail), new { id = invoice.Id });
    }

    // ── MARK SENT ─────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkSent(Guid id)
    {
        var invoice = await _db.Invoices.FindAsync(id);
        if (invoice == null) return NotFound();

        if (invoice.Status != InvoiceStatus.Draft)
        {
            TempData["Error"] = "Only draft invoices can be marked as sent.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        invoice.Status = InvoiceStatus.Sent;
        invoice.SentAt = DateTime.UtcNow;
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.UpdatedByUserId = userId;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Invoice marked as sent.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── RECORD PAYMENT ────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordPayment(RecordPaymentViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Invalid payment details.";
            return RedirectToAction(nameof(Detail), new { id = vm.InvoiceId });
        }

        var invoice = await _db.Invoices.FindAsync(vm.InvoiceId);
        if (invoice == null) return NotFound();

        if (vm.Amount > invoice.BalanceDue)
        {
            TempData["Error"] =
                $"Payment amount cannot exceed balance due of MK {invoice.BalanceDue:N2}.";
            return RedirectToAction(nameof(Detail), new { id = vm.InvoiceId });
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        _db.Payments.Add(new Payment
        {
            InvoiceId = vm.InvoiceId,
            PaymentDate = vm.PaymentDate,
            Amount = vm.Amount,
            PaymentMethod = vm.PaymentMethod,
            Reference = vm.Reference,
            Notes = vm.Notes,
            CreatedByUserId = userId
        });

        invoice.AmountPaid += vm.Amount;
        invoice.BalanceDue = invoice.TotalAmount - invoice.AmountPaid;
        invoice.Status = invoice.BalanceDue <= 0
            ? InvoiceStatus.Paid
            : InvoiceStatus.PartiallyPaid;
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.UpdatedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Billing, EventType.Success,
            $"Payment recorded on invoice: {invoice.InvoiceNumber} — MK {vm.Amount:N2}",
            vm.InvoiceId, "Invoice");

        TempData["Success"] = $"Payment of MK {vm.Amount:N2} recorded successfully.";
        return RedirectToAction(nameof(Detail), new { id = vm.InvoiceId });
    }

    // ── VOID ──────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner")]
    public async Task<IActionResult> Void(Guid id, string reason)
    {
        var invoice = await _db.Invoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted);

        if (invoice == null) return NotFound();

        if (invoice.Status == InvoiceStatus.Voided)
        {
            TempData["Error"] = "Invoice is already voided.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        // Release timesheet entries
        var linkedEntries = await _db.TimesheetEntries
            .Where(t => t.InvoiceId == id)
            .ToListAsync();
        foreach (var entry in linkedEntries)
        {
            entry.IsIncludedOnInvoice = false;
            entry.InvoiceId = null;
        }

        // Release disbursements
        var disbLineIds = invoice.Lines
            .Where(l => l.LineType == InvoiceLineType.Disbursement)
            .Select(l => l.Id).ToList();

        var linkedDisb = await _db.Disbursements
            .Where(d => d.InvoiceLineId.HasValue &&
                disbLineIds.Contains(d.InvoiceLineId.Value))
            .ToListAsync();
        foreach (var d in linkedDisb)
        {
            d.IsIncludedOnInvoice = false;
            d.InvoiceLineId = null;
        }

        invoice.Status = InvoiceStatus.Voided;
        invoice.VoidedAt = DateTime.UtcNow;
        invoice.VoidedByUserId = userId;
        invoice.VoidReason = reason;
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.UpdatedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Billing, EventType.Success,
            $"Invoice voided: {invoice.InvoiceNumber}", id, "Invoice");

        TempData["Success"] =
            "Invoice voided. Timesheet entries are available for re-billing.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── PAYMENTS LIST ─────────────────────────────────────────────────────────
    public async Task<IActionResult> Payments(
        Guid? clientId, Guid? caseId, string? from, string? to)
    {
        var query = _db.Payments
            .Include(p => p.Invoice).ThenInclude(i => i.Case)
            .Include(p => p.Invoice).ThenInclude(i => i.Client)
            .Include(p => p.CreatedBy)
            .AsQueryable();

        if (clientId.HasValue)
            query = query.Where(p => p.Invoice.ClientId == clientId);
        if (caseId.HasValue)
            query = query.Where(p => p.Invoice.CaseId == caseId);
        if (!string.IsNullOrWhiteSpace(from) &&
            DateOnly.TryParse(from, out var fromDate))
            query = query.Where(p => p.PaymentDate >= fromDate);
        if (!string.IsNullOrWhiteSpace(to) &&
            DateOnly.TryParse(to, out var toDate))
            query = query.Where(p => p.PaymentDate <= toDate);

        var payments = await query
            .OrderByDescending(p => p.PaymentDate)
            .Select(p => new PaymentListRow
            {
                Id = p.Id,
                PaymentDate = p.PaymentDate,
                Amount = p.Amount,
                PaymentMethod = p.PaymentMethod.ToString(),
                Reference = p.Reference,
                InvoiceNumber = p.Invoice.InvoiceNumber,
                InvoiceId = p.Invoice.Id,
                CaseNumber = p.Invoice.Case.CaseNumber,
                CaseId = p.Invoice.CaseId,
                ClientName = p.Invoice.Client.DisplayName,
                ClientId = p.Invoice.ClientId,
                RecordedBy = p.CreatedBy.FirstName + " " + p.CreatedBy.LastName
            })
            .ToListAsync();

        ViewBag.TotalAmount = payments.Sum(p => p.Amount);
        ViewBag.TotalCount = payments.Count;
        ViewBag.ClientId = clientId;
        ViewBag.CaseId = caseId;
        ViewBag.From = from;
        ViewBag.To = to;
        ViewBag.Clients = await _db.Clients
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.DisplayName)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.DisplayName
            }).ToListAsync();

        return View(payments);
    }

    // ── PRINT VIEW ────────────────────────────────────────────────────────────
    public async Task<IActionResult> PrintView(Guid id)
    {
        var invoice = await _db.Invoices
            .Include(i => i.Case)
            .Include(i => i.Client)
            .Include(i => i.Lines.OrderBy(l => l.SortOrder))
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted);

        if (invoice == null) return NotFound();

        var settings = await _db.TenantSettings.FirstOrDefaultAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);

        var vm = new InvoiceDetailViewModel
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            CaseId = invoice.CaseId,
            CaseNumber = invoice.Case.CaseNumber,
            CaseTitle = invoice.Case.Title,
            ClientId = invoice.ClientId,
            ClientName = invoice.Client.DisplayName,
            ClientAddress = invoice.Client.PhysicalAddress,
            ClientEmail = invoice.Client.Email,
            InvoiceType = invoice.InvoiceType,
            Status = invoice.Status,
            InvoiceDate = invoice.InvoiceDate,
            DueDate = invoice.DueDate,
            Notes = invoice.Notes,
            SubTotal = invoice.SubTotal,
            TaxRate = invoice.TaxRate,
            TaxLabel = settings?.TaxLabel ?? "VAT",
            LevyLabel = settings?.LevyLabel ?? "Levy",
            LevyEnabled = settings?.LevyEnabled ?? false,
            TaxAmount = invoice.TaxAmount,
            TotalAmount = invoice.TotalAmount,
            AmountPaid = invoice.AmountPaid,
            BalanceDue = invoice.BalanceDue,
            Currency = invoice.Currency,
            IsOverdue = invoice.DueDate.HasValue &&
                invoice.DueDate.Value < today &&
                invoice.Status != InvoiceStatus.Paid &&
                invoice.Status != InvoiceStatus.Voided,
            Lines = invoice.Lines.Select(l => new InvoiceLineDetailViewModel
            {
                Id = l.Id,
                Description = l.Description,
                LineType = l.LineType,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                Discount = l.Discount,
                LineTotal = l.LineTotal,
                SortOrder = l.SortOrder
            }).ToList(),
            Payments = invoice.Payments
                .OrderByDescending(p => p.PaymentDate)
                .Select(p => new PaymentViewModel
                {
                    Id = p.Id,
                    PaymentDate = p.PaymentDate,
                    Amount = p.Amount,
                    PaymentMethod = p.PaymentMethod.ToString(),
                    Reference = p.Reference
                }).ToList()
        };

        ViewBag.FirmName = settings?.FirmName ?? "Law Firm";
        ViewBag.PrimaryColor = settings?.PrimaryColor ?? "#696cff";

        return View(vm);
    }

    // ── AJAX ──────────────────────────────────────────────────────────────────
    public async Task<IActionResult> GetCasePreview(Guid caseId)
    {
        var preview = await BuildPreviewAsync(caseId);
        return Json(preview);
    }

    public async Task<IActionResult> GetUnbilledDisbursements(Guid caseId)
    {
        var disbursements = await _db.Disbursements
            .Where(d => d.CaseId == caseId
                && d.IsBillable
                && !d.IsIncludedOnInvoice
                && !d.IsDeleted)
            .Select(d => new
            {
                id = d.Id,
                description = d.Description,
                date = d.IncurredDate.ToString("dd MMM yyyy"),
                amount = d.Amount
            })
            .ToListAsync();

        return Json(disbursements);
    }

    public async Task<IActionResult> DownloadPdf(Guid id)
    {
        var invoice = await _db.Invoices
            .Include(i => i.Case)
            .Include(i => i.Client)
            .Include(i => i.Lines.OrderBy(l => l.SortOrder))
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted);

        if (invoice == null) return NotFound();

        var settings = await _db.TenantSettings.FirstOrDefaultAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);

        var vm = new InvoiceDetailViewModel
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            CaseId = invoice.CaseId,
            CaseNumber = invoice.Case.CaseNumber,
            CaseTitle = invoice.Case.Title,
            ClientId = invoice.ClientId,
            ClientName = invoice.Client.DisplayName,
            ClientAddress = invoice.Client.PhysicalAddress,
            ClientEmail = invoice.Client.Email,
            InvoiceType = invoice.InvoiceType,
            Status = invoice.Status,
            InvoiceDate = invoice.InvoiceDate,
            DueDate = invoice.DueDate,
            Notes = invoice.Notes,
            SubTotal = invoice.SubTotal,
            TaxRate = invoice.TaxRate,
            TaxLabel = settings?.TaxLabel ?? "VAT",
            TaxAmount = invoice.TaxAmount,
            LevyLabel = settings?.LevyLabel ?? "Levy",
            LevyEnabled = settings?.LevyEnabled ?? false,
            LevyAmount = invoice.Lines
                .Where(l => l.Description.StartsWith(settings?.LevyLabel ?? "Levy"))
                .Sum(l => l.LineTotal),
            TotalAmount = invoice.TotalAmount,
            AmountPaid = invoice.AmountPaid,
            BalanceDue = invoice.BalanceDue,
            Currency = invoice.Currency,
            IsOverdue = invoice.DueDate.HasValue &&
                invoice.DueDate.Value < today &&
                invoice.Status != InvoiceStatus.Paid &&
                invoice.Status != InvoiceStatus.Voided,
            Lines = invoice.Lines.Select(l => new InvoiceLineDetailViewModel
            {
                Id = l.Id,
                Description = l.Description,
                LineType = l.LineType,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                Discount = l.Discount,
                LineTotal = l.LineTotal,
                SortOrder = l.SortOrder
            }).ToList(),
            Payments = invoice.Payments
                .OrderByDescending(p => p.PaymentDate)
                .Select(p => new PaymentViewModel
                {
                    Id = p.Id,
                    PaymentDate = p.PaymentDate,
                    Amount = p.Amount,
                    PaymentMethod = p.PaymentMethod.ToString(),
                    Reference = p.Reference
                }).ToList()
        };

        var firmName = settings?.FirmName ?? "Law Firm";
        var primaryColor = settings?.PrimaryColor ?? "#696cff";

        var pdfBytes = _pdf.GenerateInvoicePdf(vm, firmName, primaryColor);

        return File(pdfBytes, "application/pdf",
            $"Invoice_{invoice.InvoiceNumber}.pdf");
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<InvoicePreviewViewModel> BuildPreviewAsync(Guid caseId)
    {
        var c = await _db.Cases
            .Include(ca => ca.Client)
            .FirstOrDefaultAsync(ca => ca.Id == caseId);

        if (c == null) return new InvoicePreviewViewModel();

        var alreadyBilled = await _db.Invoices
            .Where(i => i.CaseId == caseId &&
                i.Status != InvoiceStatus.Voided && !i.IsDeleted)
            .SumAsync(i => i.TotalAmount);

        var entries = await _db.TimesheetEntries
            .Include(t => t.User)
            .Where(t => t.CaseId == caseId
                && !t.IsDeleted
                && t.ApprovalStatus == ApprovalStatus.Approved
                && !t.IsIncludedOnInvoice)
            .OrderBy(t => t.WorkDate)
            .ToListAsync();

        var groups = entries
            .GroupBy(t => t.UserId)
            .Select(g => new TimesheetGroupViewModel
            {
                UserId = g.Key,
                GrinderName = $"{g.First().User.FirstName} {g.First().User.LastName}".Trim(),
                TotalMinutes = g.Sum(t => t.DurationMinutes),
                ChargeRate = g.First().ChargeRateApplied,
                TotalValue = g.Sum(t => t.GrossAmount),
                EntryIds = g.Select(t => t.Id).ToList()
            }).ToList();

        var unbilledDisb = await _db.Disbursements
            .Where(d => d.CaseId == caseId
                && d.IsBillable
                && !d.IsIncludedOnInvoice
                && !d.IsDeleted)
            .Select(d => new DisbursementPreviewViewModel
            {
                Id = d.Id,
                Description = d.Description,
                IncurredDate = d.IncurredDate,
                Amount = d.Amount
            }).ToListAsync();

        return new InvoicePreviewViewModel
        {
            CaseId = caseId,
            CaseNumber = c.CaseNumber,
            CaseTitle = c.Title,
            ClientName = c.Client.DisplayName,
            ClientAddress = c.Client.PhysicalAddress ?? string.Empty,
            BillingType = c.BillingType,
            FixedContractAmount = c.FixedContractAmount,
            AlreadyBilled = alreadyBilled,
            RemainingContract = c.FixedContractAmount.HasValue
                ? c.FixedContractAmount.Value - alreadyBilled : 0,
            TimesheetGroups = groups,
            TotalPendingMinutes = entries.Sum(t => t.DurationMinutes),
            TotalPendingValue = entries.Sum(t => t.GrossAmount),
            UnbilledDisbursements = unbilledDisb
        };
    }

    private static string GenerateInvoiceNumber(Core.Models.Core.TenantSettings? settings)
    {
        var prefix = settings?.InvoicePrefix ?? "INV-";
        var nextNum = settings?.InvoiceNextNumber ?? 1;
        return $"{prefix}{nextNum:D4}";
    }

    private async Task<List<SelectListItem>> GetCaseSelectListAsync()
    {
        var cases = await _db.Cases
            .Where(c => !c.IsDeleted)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new { c.Id, c.CaseNumber, c.Title })
            .ToListAsync();

        return cases.Select(c => new SelectListItem
        {
            Value = c.Id.ToString(),
            Text = c.CaseNumber + " — " + c.Title
        }).ToList();
    }

    private async Task<List<SelectListItem>> GetServiceSelectListAsync()
    {
        return await _db.Services
            .Where(s => s.IsActive && !s.IsDeleted)
            .OrderBy(s => s.Name)
            .Select(s => new SelectListItem
            {
                Value = s.Id.ToString(),
                Text = s.Name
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
