namespace NewageLegal.Web.ViewModels.Reports;

public class ReportFilterViewModel
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? UserId { get; set; }
    public Guid? ClientId { get; set; }
    public Guid? CaseId { get; set; }
    public string? Period { get; set; }
}

public class TimeUtilisationReportViewModel
{
    public ReportFilterViewModel Filter { get; set; } = new();
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public List<TimeUtilisationRow> Rows { get; set; } = new();
    public int TotalMinutes { get; set; }
    public int TotalBillableMinutes { get; set; }
    public int TotalNonBillableMinutes { get; set; }
    public decimal TotalValue { get; set; }
    public decimal BillablePercentage =>
        TotalMinutes > 0 ? Math.Round(TotalBillableMinutes * 100m / TotalMinutes, 1) : 0;
}

public class TimeUtilisationRow
{
    public Guid UserId { get; set; }
    public string GrinderName { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public int TotalMinutes { get; set; }
    public int BillableMinutes { get; set; }
    public int NonBillableMinutes { get; set; }
    public int ApprovedMinutes { get; set; }
    public int PendingMinutes { get; set; }
    public decimal TotalValue { get; set; }
    public decimal BillableValue { get; set; }
    public int EntryCount { get; set; }
    public string TotalHours => $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
    public string BillableHours => $"{BillableMinutes / 60}h {BillableMinutes % 60}m";
    public decimal BillablePercentage =>
        TotalMinutes > 0 ? Math.Round(BillableMinutes * 100m / TotalMinutes, 1) : 0;
}

public class BillingSummaryReportViewModel
{
    public ReportFilterViewModel Filter { get; set; } = new();
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public List<BillingSummaryRow> Rows { get; set; } = new();
    public decimal TotalInvoiced { get; set; }
    public decimal TotalCollected { get; set; }
    public decimal TotalOutstanding { get; set; }
}

public class BillingSummaryRow
{
    public Guid ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public int InvoiceCount { get; set; }
    public decimal TotalInvoiced { get; set; }
    public decimal TotalCollected { get; set; }
    public decimal TotalOutstanding { get; set; }
    public decimal CollectionRate =>
        TotalInvoiced > 0 ? Math.Round(TotalCollected * 100m / TotalInvoiced, 1) : 0;
}

public class CaseProfitabilityReportViewModel
{
    public ReportFilterViewModel Filter { get; set; } = new();
    public List<CaseProfitabilityRow> Rows { get; set; } = new();
    public decimal TotalTimeValue { get; set; }
    public decimal TotalBilled { get; set; }
    public decimal TotalCollected { get; set; }
}

public class CaseProfitabilityRow
{
    public Guid CaseId { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string CaseTitle { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string BillingType { get; set; } = string.Empty;
    public int TotalMinutes { get; set; }
    public decimal TimeValue { get; set; }
    public decimal TotalBilled { get; set; }
    public decimal TotalCollected { get; set; }
    public decimal Outstanding { get; set; }
    public decimal RealisationRate =>
        TimeValue > 0 ? Math.Round(TotalBilled * 100m / TimeValue, 1) : 0;
    public string TotalHours => $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
}

public class AgedDebtorsReportViewModel
{
    public DateOnly AsAt { get; set; }
    public List<AgedDebtorRow> Rows { get; set; } = new();
    public decimal TotalCurrent { get; set; }
    public decimal Total30 { get; set; }
    public decimal Total60 { get; set; }
    public decimal Total90Plus { get; set; }
    public decimal GrandTotal { get; set; }
}

public class AgedDebtorRow
{
    public Guid ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public decimal Current { get; set; }
    public decimal Days30 { get; set; }
    public decimal Days60 { get; set; }
    public decimal Days90Plus { get; set; }
    public decimal Total => Current + Days30 + Days60 + Days90Plus;
    public int InvoiceCount { get; set; }
}

public class WeeklyBillingReportViewModel
{
    public DateOnly WeekStart { get; set; }
    public DateOnly WeekEnd { get; set; }
    public string WeekLabel => $"{WeekStart:dd MMM} – {WeekEnd:dd MMM, yyyy}";
    public List<WeeklyGrinderRow> Grinders { get; set; } = new();
    public decimal TotalBudgetHours => Grinders.Sum(g => g.BudgetHours);
    public decimal TotalActualHours => Grinders.Sum(g => g.ActualHours);
    public decimal TotalBudgetAmount => Grinders.Sum(g => g.BudgetAmount);
    public decimal TotalActualBilledValue => Grinders.Sum(g => g.ActualBilledValue);
    public decimal FirmPerformanceRate =>
        TotalBudgetHours > 0 ? Math.Round(TotalActualHours / TotalBudgetHours * 100, 0) : 0;
    public decimal FirmBillingPerformance =>
        TotalBudgetAmount > 0
            ? Math.Round(TotalActualBilledValue / TotalBudgetAmount * 100, 0) : 0;
    public decimal InvoicesIssued { get; set; }
    public decimal InvoicePercentage =>
        TotalActualBilledValue > 0
            ? Math.Round(InvoicesIssued / TotalActualBilledValue * 100, 0) : 0;
    public string PreparedBy { get; set; } = string.Empty;
}

public class WeeklyGrinderRow
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal BudgetHours { get; set; }
    public decimal ActualHours { get; set; }
    public decimal BudgetAmount { get; set; }
    public decimal ActualBilledValue { get; set; }
    public int EntryCount { get; set; }
    public decimal HoursPerformanceRate =>
        BudgetHours > 0 ? Math.Round(ActualHours / BudgetHours * 100, 0) : 0;
    public decimal BillingPerformanceRate =>
        BudgetAmount > 0 ? Math.Round(ActualBilledValue / BudgetAmount * 100, 0) : 0;
    public bool IsGoodWeek => HoursPerformanceRate >= 100;
    public string PerformanceNarrative()
    {
        var firstName = Name.Split(' ')[0];
        return $"This week {Name}'s hours entered are {ActualHours:F1} hours " +
               $"out of {BudgetHours:F0} available hours. " +
               $"This was a {(IsGoodWeek ? "good" : "bad")} week for {firstName} " +
               $"and it gives {(IsGoodWeek ? "him" : "her")} a performance rate of " +
               $"{HoursPerformanceRate}%.";
    }
}

public class CaseAnalysisReportViewModel
{
    public Guid CaseId { get; set; }
    public string CaseNumber { get; set; } = string.Empty;
    public string CaseTitle { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string BillingType { get; set; } = string.Empty;
    public List<CaseGrinderAnalysis> Grinders { get; set; } = new();
    public List<CaseActivityAnalysis> Activities { get; set; } = new();
    public int TotalMinutes { get; set; }
    public int TotalBillableMinutes { get; set; }
    public decimal TotalValue { get; set; }
    public string TotalHours => $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
}

public class CaseGrinderAnalysis
{
    public Guid UserId { get; set; }
    public string GrinderName { get; set; } = string.Empty;
    public int TotalMinutes { get; set; }
    public int BillableMinutes { get; set; }
    public decimal TotalValue { get; set; }
    public decimal ShareOfHours { get; set; }
    public string TotalHours => $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
    public string BillableHours => $"{BillableMinutes / 60}h {BillableMinutes % 60}m";
    public List<GrinderActivityBreakdown> ActivityBreakdown { get; set; } = new();
}

public class GrinderActivityBreakdown
{
    public string ActivityName { get; set; } = string.Empty;
    public int Minutes { get; set; }
    public decimal Value { get; set; }
    public string Hours => $"{Minutes / 60}h {Minutes % 60}m";
}

public class CaseActivityAnalysis
{
    public string ActivityName { get; set; } = string.Empty;
    public int TotalMinutes { get; set; }
    public decimal TotalValue { get; set; }
    public decimal ShareOfHours { get; set; }
    public string TotalHours => $"{TotalMinutes / 60}h {TotalMinutes % 60}m";
}
