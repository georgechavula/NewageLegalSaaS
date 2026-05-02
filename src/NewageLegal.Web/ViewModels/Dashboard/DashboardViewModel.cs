namespace NewageLegal.Web.ViewModels.Dashboard;

public class DashboardViewModel
{
    public bool IsManager { get; set; }
    public bool IsLawFirm { get; set; }

    // ── KPI Cards ─────────────────────────────────────────────────────────────
    public int ActiveCases { get; set; }
    public int PendingTimesheetApprovals { get; set; }
    public int OverdueInvoices { get; set; }
    public int TasksDueToday { get; set; }

    // ── My Week ───────────────────────────────────────────────────────────────
    public int MyMinutesThisWeek { get; set; }
    public decimal MyValueThisWeek { get; set; }
    public int MyPendingEntries { get; set; }
    public string MyTimeThisWeek =>
        $"{MyMinutesThisWeek / 60}h {MyMinutesThisWeek % 60}m";

    // ── Billing (managers/accounts) ───────────────────────────────────────────
    public decimal OutstandingBalance { get; set; }
    public decimal BilledThisMonth { get; set; }
    public decimal CollectedThisMonth { get; set; }
    public decimal UnbilledApprovedTime { get; set; }
    public decimal UnbilledDisbursements { get; set; }

    // ── Chart ─────────────────────────────────────────────────────────────────
    public int ChartMonth { get; set; }
    public int ChartYear { get; set; }

    // ── Lists ─────────────────────────────────────────────────────────────────
    public List<PendingApprovalRow> PendingApprovals { get; set; } = new();
    public List<OverdueInvoiceRow> OverdueInvoiceList { get; set; } = new();
    public List<TaskDueTodayRow> TasksDueTodayList { get; set; } = new();
    public List<RecentActivityRow> RecentActivity { get; set; } = new();
}

public class PendingApprovalRow
{
    public Guid Id { get; set; }
    public string GrinderName { get; set; } = string.Empty;
    public string CaseNumber { get; set; } = string.Empty;
    public Guid CaseId { get; set; }
    public DateOnly WorkDate { get; set; }
    public string Duration { get; set; } = string.Empty;
    public decimal GrossAmount { get; set; }
    public DateTime SubmittedAt { get; set; }
}

public class OverdueInvoiceRow
{
    public Guid Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public Guid ClientId { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal BalanceDue { get; set; }
    public int DaysOverdue { get; set; }
}

public class TaskDueTodayRow
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public Guid? CaseId { get; set; }
    public string? CaseNumber { get; set; }
    public string Priority { get; set; } = string.Empty;
    public string PriorityColor { get; set; } = string.Empty;
    public bool IsOverdue { get; set; }
}

public class RecentActivityRow
{
    public string Icon { get; set; } = string.Empty;
    public string IconColor { get; set; } = "primary";
    public string Description { get; set; } = string.Empty;
    public string TimeAgo { get; set; } = string.Empty;
    public string? LinkUrl { get; set; }
}
