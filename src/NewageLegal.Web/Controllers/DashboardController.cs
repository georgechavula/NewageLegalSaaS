using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;
using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.Timesheets;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Dashboard;

namespace NewageLegal.Web.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenant;

    public DashboardController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager,
        ITenantContext tenant)
    {
        _db = db;
        _userManager = userManager;
        _tenant = tenant;
    }

    public async Task<IActionResult> Index()
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var isManager = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Manager") || User.IsInRole("Director") ||
                        User.IsInRole("Head of Legal");
        var isAccounts = User.IsInRole("Accounts");
        var isLawFirm = _tenant.OrgType == OrgType.LawFirm;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var weekStart = today.AddDays(-(int)DateTime.Today.DayOfWeek + 1);
        var monthStart = new DateOnly(today.Year, today.Month, 1);

        var vm = new DashboardViewModel
        {
            IsManager = isManager,
            IsLawFirm = isLawFirm,
            ChartMonth = today.Month,
            ChartYear = today.Year
        };

        // ── KPI: Active Cases ─────────────────────────────────────────────────
        vm.ActiveCases = isManager
            ? await _db.Cases
                .Where(c => !c.IsDeleted && !c.ClosedDate.HasValue)
                .CountAsync()
            : await _db.CaseTeamMembers
                .Where(m => m.UserId == currentUserId && m.IsActive &&
                    !m.Case.IsDeleted && !m.Case.ClosedDate.HasValue)
                .CountAsync();

        // ── KPI: Tasks Due Today ──────────────────────────────────────────────
        var tasksDueQuery = _db.Tasks
            .Where(t => !t.IsDeleted &&
                !t.TaskStatus.IsCompletedState &&
                t.DueDate.HasValue &&
                t.DueDate.Value.Date <= DateTime.Today);

        if (!isManager)
            tasksDueQuery = tasksDueQuery.Where(t =>
                t.Assignees.Any(a => a.UserId == currentUserId));

        vm.TasksDueToday = await tasksDueQuery.CountAsync();

        // ── KPI: Pending Timesheets (LawFirm) ─────────────────────────────────
        if (isLawFirm)
        {
            vm.PendingTimesheetApprovals = isManager
                ? await _db.TimesheetEntries
                    .Where(t => !t.IsDeleted &&
                        t.ApprovalStatus == ApprovalStatus.Pending)
                    .CountAsync()
                : await _db.TimesheetEntries
                    .Where(t => t.UserId == currentUserId && !t.IsDeleted &&
                        t.ApprovalStatus == ApprovalStatus.Pending)
                    .CountAsync();

            // ── KPI: Overdue Invoices (managers/accounts) ─────────────────────
            if (isManager || isAccounts)
            {
                vm.OverdueInvoices = await _db.Invoices
                    .Where(i => !i.IsDeleted &&
                        i.DueDate.HasValue && i.DueDate.Value < today &&
                        i.Status != InvoiceStatus.Paid &&
                        i.Status != InvoiceStatus.Voided)
                    .CountAsync();

                vm.OutstandingBalance = await _db.Invoices
                    .Where(i => !i.IsDeleted &&
                        i.Status != InvoiceStatus.Voided &&
                        i.Status != InvoiceStatus.Paid)
                    .SumAsync(i => i.BalanceDue);
            }

            // ── My Time This Week ─────────────────────────────────────────────
            var myTimeEntries = await _db.TimesheetEntries
                .Where(t => t.UserId == currentUserId &&
                    !t.IsDeleted && t.WorkDate >= weekStart)
                .ToListAsync();

            vm.MyMinutesThisWeek = myTimeEntries.Sum(t => t.DurationMinutes);
            vm.MyValueThisWeek = myTimeEntries.Sum(t => t.GrossAmount);
            vm.MyPendingEntries = myTimeEntries
                .Count(t => t.ApprovalStatus == ApprovalStatus.Pending);

            // ── Pending Approvals List (managers) ─────────────────────────────
            if (isManager)
            {
                vm.PendingApprovals = await _db.TimesheetEntries
                    .Include(t => t.User)
                    .Include(t => t.Case)
                    .Where(t => !t.IsDeleted &&
                        t.ApprovalStatus == ApprovalStatus.Pending)
                    .OrderBy(t => t.CreatedAt)
                    .Take(8)
                    .Select(t => new PendingApprovalRow
                    {
                        Id = t.Id,
                        GrinderName = t.User.FirstName + " " + t.User.LastName,
                        CaseNumber = t.Case != null ? t.Case.CaseNumber : "Admin",
                        CaseId = t.CaseId ?? Guid.Empty,
                        WorkDate = t.WorkDate,
                        Duration = $"{t.DurationMinutes / 60}h {t.DurationMinutes % 60}m",
                        GrossAmount = t.GrossAmount,
                        SubmittedAt = t.CreatedAt
                    })
                    .ToListAsync();
            }

            // ── Overdue Invoices List ─────────────────────────────────────────
            if (isManager || isAccounts)
            {
                vm.OverdueInvoiceList = await _db.Invoices
                    .Include(i => i.Client)
                    .Where(i => !i.IsDeleted &&
                        i.DueDate.HasValue && i.DueDate.Value < today &&
                        i.Status != InvoiceStatus.Paid &&
                        i.Status != InvoiceStatus.Voided)
                    .OrderBy(i => i.DueDate)
                    .Take(6)
                    .Select(i => new OverdueInvoiceRow
                    {
                        Id = i.Id,
                        InvoiceNumber = i.InvoiceNumber,
                        ClientName = i.Client.DisplayName,
                        ClientId = i.ClientId,
                        DueDate = i.DueDate!.Value,
                        BalanceDue = i.BalanceDue,
                        DaysOverdue = today.DayNumber - i.DueDate!.Value.DayNumber
                    })
                    .ToListAsync();

                // ── Billing Summary ───────────────────────────────────────────
                vm.BilledThisMonth = await _db.Invoices
                    .Where(i => !i.IsDeleted &&
                        i.Status != InvoiceStatus.Voided &&
                        i.InvoiceDate >= monthStart)
                    .SumAsync(i => i.TotalAmount);

                vm.CollectedThisMonth = await _db.Payments
                    .Where(p => p.PaymentDate >= monthStart)
                    .SumAsync(p => p.Amount);

                vm.UnbilledApprovedTime = await _db.TimesheetEntries
                    .Where(t => !t.IsDeleted && t.IsBillable &&
                        !t.IsIncludedOnInvoice &&
                        t.ApprovalStatus == ApprovalStatus.Approved)
                    .SumAsync(t => t.GrossAmount);

                vm.UnbilledDisbursements = await _db.Disbursements
                    .Where(d => !d.IsDeleted && d.IsBillable &&
                        !d.IsIncludedOnInvoice)
                    .SumAsync(d => d.Amount);
            }
        }

        // ── Tasks Due Today List ──────────────────────────────────────────────
        vm.TasksDueTodayList = await tasksDueQuery
            .Include(t => t.TaskPriority)
            .Include(t => t.Case)
            .OrderBy(t => t.DueDate)
            .Take(6)
            .Select(t => new TaskDueTodayRow
            {
                Id = t.Id,
                Title = t.Title,
                CaseId = t.CaseId,
                CaseNumber = t.Case != null ? t.Case.CaseNumber : null,
                Priority = t.TaskPriority.Name,
                PriorityColor = t.TaskPriority.ColorHex,
                IsOverdue = t.DueDate!.Value.Date < DateTime.Today
            })
            .ToListAsync();

        // ── Recent Activity ───────────────────────────────────────────────────
        var activity = new List<RecentActivityRow>();

        if (isLawFirm)
        {
            var recentTime = await _db.TimesheetEntries
                .Include(t => t.User)
                .Include(t => t.Case)
                .Where(t => !t.IsDeleted &&
                    (isManager || t.UserId == currentUserId))
                .OrderByDescending(t => t.CreatedAt)
                .Take(4)
                .ToListAsync();

            activity.AddRange(recentTime.Select(t => new RecentActivityRow
            {
                Icon = "bx-time",
                IconColor = "primary",
                Description = $"{t.User.FirstName} logged " +
                    $"{t.DurationMinutes / 60}h {t.DurationMinutes % 60}m" +
                    (t.Case != null ? $" on {t.Case.CaseNumber}" : " (Admin)"),
                TimeAgo = TimeAgo(t.CreatedAt),
                LinkUrl = $"/Timesheets"
            }));

            if (isManager || isAccounts)
            {
                var recentInvoices = await _db.Invoices
                    .Include(i => i.Client)
                    .Where(i => !i.IsDeleted)
                    .OrderByDescending(i => i.CreatedAt)
                    .Take(3)
                    .ToListAsync();

                activity.AddRange(recentInvoices.Select(i => new RecentActivityRow
                {
                    Icon = "bx-receipt",
                    IconColor = "success",
                    Description = $"Invoice {i.InvoiceNumber} — " +
                        $"{i.Client.DisplayName} — MK {i.TotalAmount:N2}",
                    TimeAgo = TimeAgo(i.CreatedAt),
                    LinkUrl = $"/Invoices/Detail/{i.Id}"
                }));
            }
        }

        var recentCases = await _db.Cases
            .Include(c => c.Client)
            .Where(c => !c.IsDeleted)
            .OrderByDescending(c => c.CreatedAt)
            .Take(3)
            .ToListAsync();

        activity.AddRange(recentCases.Select(c => new RecentActivityRow
        {
            Icon = "bx-briefcase",
            IconColor = "info",
            Description = $"Case {c.CaseNumber} opened — {c.Client.DisplayName}",
            TimeAgo = TimeAgo(c.CreatedAt),
            LinkUrl = $"/Cases/Detail/{c.Id}"
        }));

        vm.RecentActivity = activity
            .OrderByDescending(a => a.TimeAgo)
            .Take(8)
            .ToList();

        return View(vm);
    }

    // ── Chart endpoints ───────────────────────────────────────────────────────
    public async Task<IActionResult> DailyChart(int month, int year)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var isManager = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Manager");

        var startDate = new DateOnly(year, month, 1);
        var endDate = startDate.AddMonths(1).AddDays(-1);

        var query = _db.TimesheetEntries
            .Where(t => !t.IsDeleted &&
                t.WorkDate >= startDate &&
                t.WorkDate <= endDate);

        if (!isManager)
            query = query.Where(t => t.UserId == currentUserId);

        var entries = await query
            .GroupBy(t => t.WorkDate)
            .Select(g => new
            {
                date = g.Key,
                minutes = g.Sum(t => t.DurationMinutes),
                earnings = g.Sum(t => t.GrossAmount)
            })
            .OrderBy(g => g.date)
            .ToListAsync();

        var daysInMonth = endDate.Day;
        var labels = Enumerable.Range(1, daysInMonth)
            .Select(d => d.ToString()).ToArray();

        var hours = Enumerable.Range(1, daysInMonth)
            .Select(d =>
            {
                var entry = entries.FirstOrDefault(e => e.date.Day == d);
                return entry != null ? Math.Round(entry.minutes / 60.0, 1) : 0;
            }).ToArray();

        var earnings = Enumerable.Range(1, daysInMonth)
            .Select(d =>
            {
                var entry = entries.FirstOrDefault(e => e.date.Day == d);
                return entry != null ? Math.Round((double)entry.earnings, 2) : 0;
            }).ToArray();

        return Json(new { labels, hours, earnings });
    }

    public async Task<IActionResult> MonthlyChart(int year)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var isManager = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Manager");

        var startDate = new DateOnly(year, 1, 1);
        var endDate = new DateOnly(year, 12, 31);

        var query = _db.TimesheetEntries
            .Where(t => !t.IsDeleted &&
                t.WorkDate >= startDate &&
                t.WorkDate <= endDate);

        if (!isManager)
            query = query.Where(t => t.UserId == currentUserId);

        var entries = await query
            .GroupBy(t => t.WorkDate.Month)
            .Select(g => new
            {
                month = g.Key,
                minutes = g.Sum(t => t.DurationMinutes),
                earnings = g.Sum(t => t.GrossAmount)
            })
            .OrderBy(g => g.month)
            .ToListAsync();

        var labels = new[]
        {
            "Jan","Feb","Mar","Apr","May","Jun",
            "Jul","Aug","Sep","Oct","Nov","Dec"
        };

        var hours = Enumerable.Range(1, 12)
            .Select(m =>
            {
                var entry = entries.FirstOrDefault(e => e.month == m);
                return entry != null ? Math.Round(entry.minutes / 60.0, 1) : 0;
            }).ToArray();

        var earnings = Enumerable.Range(1, 12)
            .Select(m =>
            {
                var entry = entries.FirstOrDefault(e => e.month == m);
                return entry != null ? Math.Round((double)entry.earnings, 2) : 0;
            }).ToArray();

        return Json(new { labels, hours, earnings });
    }

    private static string TimeAgo(DateTime dt)
    {
        var diff = DateTime.UtcNow - dt;
        if (diff.TotalMinutes < 1) return "just now";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
        if (diff.TotalDays < 7) return $"{(int)diff.TotalDays}d ago";
        return dt.ToString("dd MMM");
    }
}
