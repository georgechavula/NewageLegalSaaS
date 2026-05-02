using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Library;
using NewageLegal.Core.Models.Timesheets;
using TaskItem = NewageLegal.Core.Models.Tasks.TaskItem;

namespace NewageLegal.Core.Models.Core;

public class Case
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CaseNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid ClientId { get; set; }
    public int PracticeAreaId { get; set; }
    public int CaseStatusId { get; set; }
    public BillingType BillingType { get; set; } = BillingType.Hourly;
    public decimal? FixedContractAmount { get; set; }
    public string? ContractCurrency { get; set; }
    public DateOnly OpenedDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? ClosedDate { get; set; }
    public string? CourtReference { get; set; }
    public string? OpposingParty { get; set; }
    public string? OpposingCounsel { get; set; }
    public bool IsConfidential { get; set; } = false;
    public string? Notes { get; set; }
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedByUserId { get; set; }

    // Navigation
    public Client Client { get; set; } = null!;
    public PracticeArea PracticeArea { get; set; } = null!;
    public CaseStatus CaseStatus { get; set; } = null!;
    public ICollection<CaseTeamMember> TeamMembers { get; set; } = new List<CaseTeamMember>();
    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
    public ICollection<TimesheetEntry> TimesheetEntries { get; set; } = new List<TimesheetEntry>();
    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
    public ICollection<Disbursement> Disbursements { get; set; } = new List<Disbursement>();
    public ICollection<LibraryFolder> LibraryFolders { get; set; } = new List<LibraryFolder>();
}

public enum BillingType { Hourly = 0, FixedContract = 1, NoBilling = 2 }
