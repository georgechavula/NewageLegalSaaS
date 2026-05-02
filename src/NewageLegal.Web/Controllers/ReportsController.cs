using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.Timesheets;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Reports;

namespace NewageLegal.Web.Controllers;

[Authorize(Roles = "SuperAdmin,Partner,Manager,Accounts")]
public class ReportsController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ReportsController(TenantDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public IActionResult Index() => View();

    // ── TIME UTILISATION ──────────────────────────────────────────────────────
    public async Task<IActionResult> TimeUtilisation(
        string? period, string? from, string? to, Guid? userId, string? export)
    {
        var (fromDate, toDate) = ResolvePeriod(period, from, to);

        var query = _db.TimesheetEntries
            .Include(t => t.User)
            .Where(t => !t.IsDeleted &&
                t.WorkDate >= fromDate &&
                t.WorkDate <= toDate)
            .AsQueryable();

        if (userId.HasValue)
            query = query.Where(t => t.UserId == userId.Value);

        var entries = await query.ToListAsync();

        var rows = entries
            .GroupBy(t => t.UserId)
            .Select(g =>
            {
                var user = g.First().User;
                return new TimeUtilisationRow
                {
                    UserId = g.Key,
                    GrinderName = $"{user.FirstName} {user.LastName}".Trim(),
                    JobTitle = user.JobTitle,
                    TotalMinutes = g.Sum(t => t.DurationMinutes),
                    BillableMinutes = g.Where(t => t.IsBillable).Sum(t => t.DurationMinutes),
                    NonBillableMinutes = g.Where(t => !t.IsBillable).Sum(t => t.DurationMinutes),
                    ApprovedMinutes = g.Where(t => t.ApprovalStatus == ApprovalStatus.Approved)
                        .Sum(t => t.DurationMinutes),
                    PendingMinutes = g.Where(t => t.ApprovalStatus == ApprovalStatus.Pending)
                        .Sum(t => t.DurationMinutes),
                    TotalValue = g.Sum(t => t.GrossAmount),
                    BillableValue = g.Where(t => t.IsBillable).Sum(t => t.GrossAmount),
                    EntryCount = g.Count()
                };
            })
            .OrderByDescending(r => r.TotalMinutes)
            .ToList();

        var vm = new TimeUtilisationReportViewModel
        {
            From = fromDate, To = toDate, Rows = rows,
            TotalMinutes = rows.Sum(r => r.TotalMinutes),
            TotalBillableMinutes = rows.Sum(r => r.BillableMinutes),
            TotalNonBillableMinutes = rows.Sum(r => r.NonBillableMinutes),
            TotalValue = rows.Sum(r => r.TotalValue),
            Filter = new ReportFilterViewModel { Period = period, UserId = userId }
        };

        await LoadFilterListsAsync();

        if (export == "excel") return ExportTimeUtilisationExcel(vm);
        if (export == "print") return View("PrintTimeUtilisation", vm);
        return View(vm);
    }

    private IActionResult ExportTimeUtilisationExcel(TimeUtilisationReportViewModel vm)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Time Utilisation");
        ws.Cell(1, 1).Value = "Time Utilisation Report";
        ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = $"{vm.From:dd MMM yyyy} — {vm.To:dd MMM yyyy}";
        ws.Cell(2, 1).Style.Font.Italic = true;

        var headers = new[] { "Staff", "Job Title", "Total Hours", "Billable Hours",
            "Non-Billable", "Billable %", "Approved", "Pending",
            "Total Value (MK)", "Billable Value (MK)", "Entries" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(4, i + 1).Value = headers[i];
            ws.Cell(4, i + 1).Style.Font.Bold = true;
            ws.Cell(4, i + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#f0f0f0");
        }

        int row = 5;
        foreach (var r in vm.Rows)
        {
            ws.Cell(row, 1).Value = r.GrinderName;
            ws.Cell(row, 2).Value = r.JobTitle ?? "";
            ws.Cell(row, 3).Value = r.TotalHours;
            ws.Cell(row, 4).Value = r.BillableHours;
            ws.Cell(row, 5).Value = $"{r.NonBillableMinutes / 60}h {r.NonBillableMinutes % 60}m";
            ws.Cell(row, 6).Value = (double)r.BillablePercentage;
            ws.Cell(row, 6).Style.NumberFormat.Format = "0.0\"%\"";
            ws.Cell(row, 7).Value = $"{r.ApprovedMinutes / 60}h {r.ApprovedMinutes % 60}m";
            ws.Cell(row, 8).Value = $"{r.PendingMinutes / 60}h {r.PendingMinutes % 60}m";
            ws.Cell(row, 9).Value = (double)r.TotalValue;
            ws.Cell(row, 9).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 10).Value = (double)r.BillableValue;
            ws.Cell(row, 10).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 11).Value = r.EntryCount;
            row++;
        }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"TimeUtilisation_{vm.From:yyyyMMdd}_{vm.To:yyyyMMdd}.xlsx");
    }

    // ── BILLING SUMMARY ───────────────────────────────────────────────────────
    public async Task<IActionResult> BillingSummary(
        string? period, string? from, string? to, Guid? clientId, string? export)
    {
        var (fromDate, toDate) = ResolvePeriod(period, from, to);

        var query = _db.Invoices
            .Include(i => i.Client)
            .Include(i => i.Payments)
            .Where(i => !i.IsDeleted &&
                i.Status != InvoiceStatus.Voided &&
                i.InvoiceDate >= fromDate &&
                i.InvoiceDate <= toDate);

        if (clientId.HasValue)
            query = query.Where(i => i.ClientId == clientId.Value);

        var invoices = await query.ToListAsync();

        var rows = invoices
            .GroupBy(i => i.ClientId)
            .Select(g =>
            {
                var client = g.First().Client;
                return new BillingSummaryRow
                {
                    ClientId = g.Key,
                    ClientName = client.DisplayName,
                    InvoiceCount = g.Count(),
                    TotalInvoiced = g.Sum(i => i.TotalAmount),
                    TotalCollected = g.SelectMany(i => i.Payments).Sum(p => p.Amount),
                    TotalOutstanding = g.Sum(i => i.BalanceDue)
                };
            })
            .OrderByDescending(r => r.TotalInvoiced)
            .ToList();

        var vm = new BillingSummaryReportViewModel
        {
            From = fromDate, To = toDate, Rows = rows,
            TotalInvoiced = rows.Sum(r => r.TotalInvoiced),
            TotalCollected = rows.Sum(r => r.TotalCollected),
            TotalOutstanding = rows.Sum(r => r.TotalOutstanding),
            Filter = new ReportFilterViewModel { Period = period, ClientId = clientId }
        };

        await LoadFilterListsAsync();
        if (export == "excel") return ExportBillingSummaryExcel(vm);
        if (export == "print") return View("PrintBillingSummary", vm);
        return View(vm);
    }

    private IActionResult ExportBillingSummaryExcel(BillingSummaryReportViewModel vm)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Billing Summary");
        ws.Cell(1, 1).Value = "Billing Summary Report";
        ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = $"{vm.From:dd MMM yyyy} — {vm.To:dd MMM yyyy}";

        var headers = new[] { "Client", "Invoices", "Total Invoiced (MK)",
            "Collected (MK)", "Outstanding (MK)", "Collection Rate %" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(4, i + 1).Value = headers[i];
            ws.Cell(4, i + 1).Style.Font.Bold = true;
            ws.Cell(4, i + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#f0f0f0");
        }
        int row = 5;
        foreach (var r in vm.Rows)
        {
            ws.Cell(row, 1).Value = r.ClientName;
            ws.Cell(row, 2).Value = r.InvoiceCount;
            ws.Cell(row, 3).Value = (double)r.TotalInvoiced;
            ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 4).Value = (double)r.TotalCollected;
            ws.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 5).Value = (double)r.TotalOutstanding;
            ws.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 6).Value = (double)r.CollectionRate;
            ws.Cell(row, 6).Style.NumberFormat.Format = "0.0\"%\"";
            row++;
        }
        // Totals
        ws.Cell(row, 1).Value = "TOTAL"; ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 3).Value = (double)vm.TotalInvoiced; ws.Cell(row, 3).Style.Font.Bold = true;
        ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0.00";
        ws.Cell(row, 4).Value = (double)vm.TotalCollected; ws.Cell(row, 4).Style.Font.Bold = true;
        ws.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
        ws.Cell(row, 5).Value = (double)vm.TotalOutstanding; ws.Cell(row, 5).Style.Font.Bold = true;
        ws.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00";
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"BillingSummary_{vm.From:yyyyMMdd}_{vm.To:yyyyMMdd}.xlsx");
    }

    // ── CASE PROFITABILITY ────────────────────────────────────────────────────
    public async Task<IActionResult> CaseProfitability(
        Guid? clientId, Guid? caseId, string? export)
    {
        var query = _db.Cases
            .Include(c => c.Client)
            .Include(c => c.TimesheetEntries)
            .Include(c => c.Invoices).ThenInclude(i => i.Payments)
            .Where(c => !c.IsDeleted);

        if (clientId.HasValue) query = query.Where(c => c.ClientId == clientId.Value);
        if (caseId.HasValue) query = query.Where(c => c.Id == caseId.Value);

        var cases = await query.ToListAsync();

        var rows = cases.Select(c =>
        {
            var timeEntries = c.TimesheetEntries.Where(t => !t.IsDeleted).ToList();
            var activeInvoices = c.Invoices
                .Where(i => !i.IsDeleted && i.Status != InvoiceStatus.Voided).ToList();
            return new CaseProfitabilityRow
            {
                CaseId = c.Id,
                CaseNumber = c.CaseNumber,
                CaseTitle = c.Title,
                ClientName = c.Client.DisplayName,
                BillingType = c.BillingType.ToString(),
                TotalMinutes = timeEntries.Sum(t => t.DurationMinutes),
                TimeValue = timeEntries.Sum(t => t.GrossAmount),
                TotalBilled = activeInvoices.Sum(i => i.TotalAmount),
                TotalCollected = activeInvoices.SelectMany(i => i.Payments).Sum(p => p.Amount),
                Outstanding = activeInvoices.Sum(i => i.BalanceDue)
            };
        })
        .Where(r => r.TotalMinutes > 0 || r.TotalBilled > 0)
        .OrderByDescending(r => r.TimeValue)
        .ToList();

        var vm = new CaseProfitabilityReportViewModel
        {
            Rows = rows,
            TotalTimeValue = rows.Sum(r => r.TimeValue),
            TotalBilled = rows.Sum(r => r.TotalBilled),
            TotalCollected = rows.Sum(r => r.TotalCollected),
            Filter = new ReportFilterViewModel { ClientId = clientId, CaseId = caseId }
        };

        await LoadFilterListsAsync();
        if (export == "excel") return ExportCaseProfitabilityExcel(vm);
        if (export == "print") return View("PrintCaseProfitability", vm);
        return View(vm);
    }

    private IActionResult ExportCaseProfitabilityExcel(CaseProfitabilityReportViewModel vm)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Case Profitability");
        ws.Cell(1, 1).Value = "Case Profitability Report";
        ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
        var headers = new[] { "Case #", "Title", "Client", "Billing Type",
            "Total Hours", "Time Value (MK)", "Total Billed (MK)",
            "Collected (MK)", "Outstanding (MK)", "Realisation %" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(3, i + 1).Value = headers[i];
            ws.Cell(3, i + 1).Style.Font.Bold = true;
            ws.Cell(3, i + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#f0f0f0");
        }
        int row = 4;
        foreach (var r in vm.Rows)
        {
            ws.Cell(row, 1).Value = r.CaseNumber;
            ws.Cell(row, 2).Value = r.CaseTitle;
            ws.Cell(row, 3).Value = r.ClientName;
            ws.Cell(row, 4).Value = r.BillingType;
            ws.Cell(row, 5).Value = r.TotalHours;
            ws.Cell(row, 6).Value = (double)r.TimeValue; ws.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 7).Value = (double)r.TotalBilled; ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 8).Value = (double)r.TotalCollected; ws.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 9).Value = (double)r.Outstanding; ws.Cell(row, 9).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 10).Value = (double)r.RealisationRate; ws.Cell(row, 10).Style.NumberFormat.Format = "0.0\"%\"";
            row++;
        }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream(); wb.SaveAs(ms);
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "CaseProfitability.xlsx");
    }

    // ── AGED DEBTORS ──────────────────────────────────────────────────────────
    public async Task<IActionResult> AgedDebtors(string? asAt, string? export)
    {
        var asAtDate = !string.IsNullOrWhiteSpace(asAt) &&
            DateOnly.TryParse(asAt, out var parsed)
                ? parsed
                : DateOnly.FromDateTime(DateTime.Today);

        var invoices = await _db.Invoices
            .Include(i => i.Client)
            .Where(i => !i.IsDeleted &&
                i.Status != InvoiceStatus.Voided &&
                i.Status != InvoiceStatus.Paid &&
                i.BalanceDue > 0)
            .ToListAsync();

        var rows = invoices
            .GroupBy(i => i.ClientId)
            .Select(g =>
            {
                var row = new AgedDebtorRow
                {
                    ClientId = g.Key,
                    ClientName = g.First().Client.DisplayName,
                    InvoiceCount = g.Count()
                };
                foreach (var inv in g)
                {
                    if (!inv.DueDate.HasValue || inv.DueDate.Value >= asAtDate)
                        row.Current += inv.BalanceDue;
                    else
                    {
                        var days = asAtDate.DayNumber - inv.DueDate.Value.DayNumber;
                        if (days <= 30) row.Days30 += inv.BalanceDue;
                        else if (days <= 60) row.Days60 += inv.BalanceDue;
                        else row.Days90Plus += inv.BalanceDue;
                    }
                }
                return row;
            })
            .Where(r => r.Total > 0)
            .OrderByDescending(r => r.Total)
            .ToList();

        var vm = new AgedDebtorsReportViewModel
        {
            AsAt = asAtDate, Rows = rows,
            TotalCurrent = rows.Sum(r => r.Current),
            Total30 = rows.Sum(r => r.Days30),
            Total60 = rows.Sum(r => r.Days60),
            Total90Plus = rows.Sum(r => r.Days90Plus),
            GrandTotal = rows.Sum(r => r.Total)
        };

        if (export == "excel") return ExportAgedDebtorsExcel(vm);
        if (export == "print") return View("PrintAgedDebtors", vm);
        return View(vm);
    }

    private IActionResult ExportAgedDebtorsExcel(AgedDebtorsReportViewModel vm)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Aged Debtors");
        ws.Cell(1, 1).Value = "Aged Debtors Report"; ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = $"As at {vm.AsAt:dd MMMM yyyy}";
        var headers = new[] { "Client", "Invoices", "Current", "1-30 Days", "31-60 Days", "60+ Days", "Total" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(4, i + 1).Value = headers[i]; ws.Cell(4, i + 1).Style.Font.Bold = true;
            ws.Cell(4, i + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#f0f0f0");
        }
        int row = 5;
        foreach (var r in vm.Rows)
        {
            ws.Cell(row, 1).Value = r.ClientName; ws.Cell(row, 2).Value = r.InvoiceCount;
            ws.Cell(row, 3).Value = (double)r.Current; ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 4).Value = (double)r.Days30; ws.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 5).Value = (double)r.Days60; ws.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 6).Value = (double)r.Days90Plus; ws.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 7).Value = (double)r.Total; ws.Cell(row, 7).Style.Font.Bold = true;
            ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }
        ws.Cell(row, 1).Value = "TOTAL"; ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 3).Value = (double)vm.TotalCurrent; ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0.00"; ws.Cell(row, 3).Style.Font.Bold = true;
        ws.Cell(row, 4).Value = (double)vm.Total30; ws.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00"; ws.Cell(row, 4).Style.Font.Bold = true;
        ws.Cell(row, 5).Value = (double)vm.Total60; ws.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00"; ws.Cell(row, 5).Style.Font.Bold = true;
        ws.Cell(row, 6).Value = (double)vm.Total90Plus; ws.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00"; ws.Cell(row, 6).Style.Font.Bold = true;
        ws.Cell(row, 7).Value = (double)vm.GrandTotal; ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00"; ws.Cell(row, 7).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream(); wb.SaveAs(ms);
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"AgedDebtors_{vm.AsAt:yyyyMMdd}.xlsx");
    }

    // ── WEEKLY BILLING ────────────────────────────────────────────────────────
    public async Task<IActionResult> WeeklyBilling(string? weekStart, string? export)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var dayOfWeek = (int)DateTime.Today.DayOfWeek;
        var mondayOffset = dayOfWeek == 0 ? -6 : -(dayOfWeek - 1);
        var defaultMonday = today.AddDays(mondayOffset);

        var weekStartDate = !string.IsNullOrWhiteSpace(weekStart) &&
            DateOnly.TryParse(weekStart, out var parsed)
                ? parsed : defaultMonday;

        var dow = (int)weekStartDate.DayOfWeek;
        if (dow != 1) weekStartDate = weekStartDate.AddDays(dow == 0 ? -6 : -(dow - 1));
        var weekEndDate = weekStartDate.AddDays(4);

        var users = await _db.Users
            .Where(u => u.IsActive && !u.IsDeleted && u.WeeklyBudgetHours > 0)
            .OrderBy(u => u.FirstName)
            .ToListAsync();

        var entries = await _db.TimesheetEntries
            .Where(t => !t.IsDeleted &&
                t.WorkDate >= weekStartDate &&
                t.WorkDate <= weekEndDate &&
                t.CaseId != null)
            .ToListAsync();

        var rows = users.Select(u =>
        {
            var userEntries = entries.Where(t => t.UserId == u.Id).ToList();
            return new WeeklyGrinderRow
            {
                UserId = u.Id,
                Name = $"{u.FirstName} {u.LastName}".Trim(),
                BudgetHours = u.WeeklyBudgetHours,
                ActualHours = userEntries.Sum(t => t.DurationMinutes) / 60m,
                BudgetAmount = u.WeeklyBudgetAmount,
                ActualBilledValue = userEntries.Sum(t => t.GrossAmount),
                EntryCount = userEntries.Count
            };
        }).Where(r => r.BudgetHours > 0).ToList();

        var invoicesIssued = await _db.Invoices
            .Where(i => !i.IsDeleted &&
                i.Status != InvoiceStatus.Voided &&
                i.InvoiceDate >= weekStartDate &&
                i.InvoiceDate <= weekEndDate)
            .SumAsync(i => i.TotalAmount);

        var currentUser = await _userManager.GetUserAsync(User);

        var vm = new WeeklyBillingReportViewModel
        {
            WeekStart = weekStartDate,
            WeekEnd = weekEndDate,
            Grinders = rows,
            InvoicesIssued = invoicesIssued,
            PreparedBy = $"{currentUser?.FirstName} {currentUser?.LastName}".Trim()
        };

        if (export == "excel") return ExportWeeklyBillingExcel(vm);
        if (export == "print") return View("PrintWeeklyBilling", vm);
        return View(vm);
    }

    private IActionResult ExportWeeklyBillingExcel(WeeklyBillingReportViewModel vm)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Weekly Billing");
        var headerBg = XLColor.FromHtml("#1F3864");
        var white = XLColor.White;

        int lastCol = 2 + vm.Grinders.Count + 1;
        ws.Column(1).Width = 30; ws.Column(2).Width = 30;
        for (int i = 3; i <= lastCol; i++) ws.Column(i).Width = 18;

        ws.Cell(1, 1).Value = "WEEKLY BILLING REPORT";
        ws.Range(ws.Cell(1, 1), ws.Cell(1, lastCol)).Merge();
        ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(1, 1).Style.Font.FontColor = white;
        ws.Cell(1, 1).Style.Fill.BackgroundColor = headerBg;
        ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        ws.Cell(2, 1).Value = "WEEK PERIOD:"; ws.Cell(2, 2).Value = vm.WeekLabel;

        ws.Cell(3, 1).Value = "ITEM"; ws.Cell(3, 2).Value = "SUB-ITEM";
        int col = 3;
        foreach (var g in vm.Grinders) { ws.Cell(3, col).Value = g.Name.ToUpper(); col++; }
        ws.Cell(3, col).Value = "TOTAL";
        ws.Range(ws.Cell(3, 1), ws.Cell(3, lastCol)).Style.Font.Bold = true;
        ws.Range(ws.Cell(3, 1), ws.Cell(3, lastCol)).Style.Fill.BackgroundColor = headerBg;
        ws.Range(ws.Cell(3, 1), ws.Cell(3, lastCol)).Style.Font.FontColor = white;

        int r = 4;
        void WriteRow(string item, string sub, Func<WeeklyGrinderRow, string> val, string total)
        {
            ws.Cell(r, 1).Value = item; ws.Cell(r, 2).Value = sub;
            int c = 3;
            foreach (var g in vm.Grinders) { ws.Cell(r, c++).Value = val(g); }
            ws.Cell(r, c).Value = total; r++;
        }

        WriteRow("Budgeted hours", "Budgeted hours", g => $"{g.BudgetHours:F0}", $"{vm.TotalBudgetHours:F0}");
        WriteRow("Available hours", "Hours available", g => $"{g.BudgetHours:F0}", $"{vm.TotalBudgetHours:F0}");
        r++;
        WriteRow("Actual hours billed", "Actual hours billed", g => $"{g.ActualHours:F1}", $"{vm.TotalActualHours:F1}");
        WriteRow("", "% of actual on budget", g => $"{g.HoursPerformanceRate:F0}%", $"{vm.FirmPerformanceRate:F0}%");
        r++;

        // Billing rows
        ws.Cell(r, 1).Value = "Budgeted billable amount"; ws.Cell(r, 1).Style.Font.Bold = true;
        col = 3;
        foreach (var g in vm.Grinders) { ws.Cell(r, col).Value = (double)g.BudgetAmount; ws.Cell(r, col).Style.NumberFormat.Format = "#,##0.00"; col++; }
        ws.Cell(r, col).Value = (double)vm.TotalBudgetAmount; ws.Cell(r, col).Style.NumberFormat.Format = "#,##0.00"; r++;

        ws.Cell(r, 1).Value = "Actually billed revenue"; ws.Cell(r, 1).Style.Font.Bold = true;
        ws.Cell(r, 2).Value = "Actually billed revenue";
        col = 3;
        foreach (var g in vm.Grinders) { ws.Cell(r, col).Value = (double)g.ActualBilledValue; ws.Cell(r, col).Style.NumberFormat.Format = "#,##0.00"; col++; }
        ws.Cell(r, col).Value = (double)vm.TotalActualBilledValue; ws.Cell(r, col).Style.NumberFormat.Format = "#,##0.00"; r++;

        WriteRow("", "% of actual on budgeted", g => $"{g.BillingPerformanceRate:F0}%", $"{vm.FirmBillingPerformance:F0}%");
        r++;

        ws.Cell(r, 1).Value = "Invoices issued"; ws.Cell(r, 2).Value = "Amount of invoices issued";
        ws.Cell(r, lastCol).Value = (double)vm.InvoicesIssued;
        ws.Cell(r, lastCol).Style.NumberFormat.Format = "#,##0.00"; r++;
        ws.Cell(r, 2).Value = "% of actual invoices on billed";
        ws.Cell(r, lastCol).Value = $"{vm.InvoicePercentage:F0}%"; r += 2;

        ws.Cell(r, 1).Value = "PREPARED BY:"; ws.Cell(r, 1).Style.Font.Bold = true;
        ws.Cell(r, 3).Value = vm.PreparedBy;

        using var ms = new MemoryStream(); wb.SaveAs(ms);
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"WeeklyBilling_{vm.WeekStart:yyyyMMdd}.xlsx");
    }

    // ── CASE ANALYSIS ─────────────────────────────────────────────────────────
    public async Task<IActionResult> CaseAnalysis(Guid? caseId, string? export)
    {
        await LoadFilterListsAsync();
        if (!caseId.HasValue) return View(new CaseAnalysisReportViewModel());

        var c = await _db.Cases
            .Include(ca => ca.Client)
            .FirstOrDefaultAsync(ca => ca.Id == caseId.Value);
        if (c == null) return NotFound();

        var entries = await _db.TimesheetEntries
            .Include(t => t.User).Include(t => t.Activity)
            .Where(t => t.CaseId == caseId && !t.IsDeleted)
            .ToListAsync();

        var totalMinutes = entries.Sum(t => t.DurationMinutes);

        var grinders = entries.GroupBy(t => t.UserId).Select(g =>
        {
            var gMinutes = g.Sum(t => t.DurationMinutes);
            return new CaseGrinderAnalysis
            {
                UserId = g.Key,
                GrinderName = $"{g.First().User.FirstName} {g.First().User.LastName}".Trim(),
                TotalMinutes = gMinutes,
                BillableMinutes = g.Where(t => t.IsBillable).Sum(t => t.DurationMinutes),
                TotalValue = g.Sum(t => t.GrossAmount),
                ShareOfHours = totalMinutes > 0 ? Math.Round(gMinutes * 100m / totalMinutes, 1) : 0,
                ActivityBreakdown = g.GroupBy(t => t.Activity?.Name ?? "Unspecified")
                    .Select(ag => new GrinderActivityBreakdown
                    {
                        ActivityName = ag.Key,
                        Minutes = ag.Sum(t => t.DurationMinutes),
                        Value = ag.Sum(t => t.GrossAmount)
                    }).OrderByDescending(a => a.Minutes).ToList()
            };
        }).OrderByDescending(g => g.TotalMinutes).ToList();

        var activities = entries.GroupBy(t => t.Activity?.Name ?? "Unspecified").Select(g =>
        {
            var aMin = g.Sum(t => t.DurationMinutes);
            return new CaseActivityAnalysis
            {
                ActivityName = g.Key,
                TotalMinutes = aMin,
                TotalValue = g.Sum(t => t.GrossAmount),
                ShareOfHours = totalMinutes > 0 ? Math.Round(aMin * 100m / totalMinutes, 1) : 0
            };
        }).OrderByDescending(a => a.TotalMinutes).ToList();

        var vm = new CaseAnalysisReportViewModel
        {
            CaseId = caseId.Value,
            CaseNumber = c.CaseNumber,
            CaseTitle = c.Title,
            ClientName = c.Client.DisplayName,
            BillingType = c.BillingType.ToString(),
            Grinders = grinders,
            Activities = activities,
            TotalMinutes = totalMinutes,
            TotalBillableMinutes = entries.Where(t => t.IsBillable).Sum(t => t.DurationMinutes),
            TotalValue = entries.Sum(t => t.GrossAmount)
        };

        if (export == "print") return View("PrintCaseAnalysis", vm);
        return View(vm);
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task LoadFilterListsAsync()
    {
        ViewBag.Users = await _db.Users
            .Where(u => u.IsActive && !u.IsDeleted)
            .OrderBy(u => u.FirstName)
            .Select(u => new SelectListItem
            {
                Value = u.Id.ToString(),
                Text = u.FirstName + " " + u.LastName
            }).ToListAsync();

        ViewBag.Clients = await _db.Clients
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.DisplayName)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.DisplayName
            }).ToListAsync();

        ViewBag.Cases = await _db.Cases
            .Where(c => !c.IsDeleted)
            .OrderBy(c => c.CaseNumber)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.CaseNumber + " — " + c.Title
            }).ToListAsync();
    }

    private static (DateOnly from, DateOnly to) ResolvePeriod(
        string? period, string? from, string? to)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return period switch
        {
            "thismonth" => (new DateOnly(today.Year, today.Month, 1), today),
            "lastmonth" => (
                new DateOnly(today.Year, today.Month, 1).AddMonths(-1),
                new DateOnly(today.Year, today.Month, 1).AddDays(-1)),
            "thisyear" => (new DateOnly(today.Year, 1, 1), today),
            "lastyear" => (new DateOnly(today.Year - 1, 1, 1),
                new DateOnly(today.Year - 1, 12, 31)),
            "custom" when DateOnly.TryParse(from, out var f) &&
                          DateOnly.TryParse(to, out var t) => (f, t),
            _ => (new DateOnly(today.Year, today.Month, 1), today)
        };
    }
}
