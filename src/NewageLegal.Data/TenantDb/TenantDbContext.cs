using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Billing;
using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.Calendar;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.Library;
using NewageLegal.Core.Models.Notifications;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Core.Models.Timesheets;
using TaskItem = NewageLegal.Core.Models.Tasks.TaskItem;
using TaskStatus = NewageLegal.Core.Models.Tasks.TaskStatus;
using TaskPriority = NewageLegal.Core.Models.Tasks.TaskPriority;
using TaskAssignee = NewageLegal.Core.Models.Tasks.TaskAssignee;
using TaskComment = NewageLegal.Core.Models.Tasks.TaskComment;

namespace NewageLegal.Data.TenantDb;

public class TenantDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public TenantDbContext(DbContextOptions<TenantDbContext> options)
        : base(options)
    {
    }

    // ── Core ──────────────────────────────────────────────────────────────────
    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<ClientContact> ClientContacts => Set<ClientContact>();
    public DbSet<Case> Cases => Set<Case>();
    public DbSet<CaseTeamMember> CaseTeamMembers => Set<CaseTeamMember>();
    public DbSet<PracticeArea> PracticeAreas => Set<PracticeArea>();
    public DbSet<CaseStatus> CaseStatuses => Set<CaseStatus>();

    // ── Tasks ─────────────────────────────────────────────────────────────────
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<TaskStatus> TaskStatuses => Set<TaskStatus>();
    public DbSet<TaskPriority> TaskPriorities => Set<TaskPriority>();
    public DbSet<TaskAssignee> TaskAssignees => Set<TaskAssignee>();
    public DbSet<TaskComment> TaskComments => Set<TaskComment>();

    // ── Timesheets ────────────────────────────────────────────────────────────
    public DbSet<TimesheetEntry> TimesheetEntries => Set<TimesheetEntry>();
    public DbSet<TimesheetActivity> TimesheetActivities => Set<TimesheetActivity>();

    // ── Billing ───────────────────────────────────────────────────────────────
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<InvoiceTimesheetLink> InvoiceTimesheetLinks => Set<InvoiceTimesheetLink>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Disbursement> Disbursements => Set<Disbursement>();

    // ── Library ───────────────────────────────────────────────────────────────
    public DbSet<LibraryFolder> LibraryFolders => Set<LibraryFolder>();
    public DbSet<LibraryDocument> LibraryDocuments => Set<LibraryDocument>();
    public DbSet<LibraryDocumentVersion> LibraryDocumentVersions => Set<LibraryDocumentVersion>();
    public DbSet<FolderPermission> FolderPermissions => Set<FolderPermission>();

    // ── Notifications ─────────────────────────────────────────────────────────
    public DbSet<Notification> Notifications => Set<Notification>();

    // ── Calendar ─────────────────────────────────────────────────────────────
    public DbSet<CalendarEvent> CalendarEvents => Set<CalendarEvent>();

    // ── System ────────────────────────────────────────────────────────────────
    public DbSet<EventLog> EventLogs => Set<EventLog>();
    public DbSet<Currency> Currencies => Set<Currency>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // ── Identity table renames ────────────────────────────────────────────
        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<ApplicationRole>().ToTable("Roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");

        // ── ApplicationUser ───────────────────────────────────────────────────
        builder.Entity<ApplicationUser>()
            .Property(u => u.DefaultChargeRate).HasPrecision(18, 2);

        // ── TenantSettings ────────────────────────────────────────────────────
        builder.Entity<TenantSettings>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.TaxRate).HasPrecision(5, 2);
            e.Property(t => t.LevyRate).HasPrecision(5, 2);
        });

        // ── Client ────────────────────────────────────────────────────────────
        builder.Entity<Client>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.IsDeleted);
            e.HasIndex(c => c.IsActive);
            e.Property(c => c.ClientType).HasConversion<int>();
            e.HasMany(c => c.Contacts)
                .WithOne(cc => cc.Client)
                .HasForeignKey(cc => cc.ClientId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(c => c.Cases)
                .WithOne(ca => ca.Client)
                .HasForeignKey(ca => ca.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── Case ──────────────────────────────────────────────────────────────
        builder.Entity<Case>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.CaseNumber).IsUnique();
            e.HasIndex(c => c.ClientId);
            e.HasIndex(c => c.CaseStatusId);
            e.HasIndex(c => c.IsDeleted);
            e.Property(c => c.BillingType).HasConversion<int>();
            e.HasOne(c => c.Client)
                .WithMany(cl => cl.Cases)
                .HasForeignKey(c => c.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.PracticeArea)
                .WithMany(p => p.Cases)
                .HasForeignKey(c => c.PracticeAreaId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.CaseStatus)
                .WithMany(cs => cs.Cases)
                .HasForeignKey(c => c.CaseStatusId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(c => c.FixedContractAmount).HasPrecision(18, 2);
        });

        // ── CaseTeamMember ────────────────────────────────────────────────────
        builder.Entity<CaseTeamMember>(e =>
        {
            e.HasKey(m => m.Id);
            e.HasIndex(m => new { m.CaseId, m.UserId }).IsUnique();
            e.Property(m => m.CaseRole).HasConversion<int>();
            e.HasOne(m => m.Case)
                .WithMany(c => c.TeamMembers)
                .HasForeignKey(m => m.CaseId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.User)
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(m => m.ChargeRateOverride).HasPrecision(18, 2);
            e.Property(m => m.EffectiveChargeRate).HasPrecision(18, 2);
        });

        // ── TaskItem ──────────────────────────────────────────────────────────
        builder.Entity<TaskItem>(e =>
        {
            e.HasKey(t => t.Id);
            e.HasIndex(t => t.CaseId);
            e.HasIndex(t => t.TaskStatusId);
            e.HasIndex(t => t.DueDate);
            e.HasIndex(t => t.IsDeleted);
            e.Property(t => t.TaskScope).HasConversion<int>();
            e.HasOne(t => t.Case)
                .WithMany(c => c.Tasks)
                .HasForeignKey(t => t.CaseId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.HasOne(t => t.TaskStatus)
                .WithMany(s => s.Tasks)
                .HasForeignKey(t => t.TaskStatusId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(t => t.TaskPriority)
                .WithMany(p => p.Tasks)
                .HasForeignKey(t => t.TaskPriorityId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(t => t.ParentTask)
                .WithMany(t => t.SubTasks)
                .HasForeignKey(t => t.ParentTaskId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        });

        // ── TaskAssignee ──────────────────────────────────────────────────────
        builder.Entity<TaskAssignee>(e =>
        {
            e.HasKey(a => a.Id);
            e.HasIndex(a => new { a.TaskId, a.UserId }).IsUnique();
            e.HasOne(a => a.Task)
                .WithMany(t => t.Assignees)
                .HasForeignKey(a => a.TaskId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── TaskComment ───────────────────────────────────────────────────────
        builder.Entity<TaskComment>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasOne(c => c.Task)
                .WithMany(t => t.Comments)
                .HasForeignKey(c => c.TaskId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.CreatedBy)
                .WithMany()
                .HasForeignKey(c => c.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── TimesheetEntry ────────────────────────────────────────────────────
        builder.Entity<TimesheetEntry>(e =>
        {
            e.HasKey(t => t.Id);
            e.HasIndex(t => t.CaseId);
            e.HasIndex(t => t.UserId);
            e.HasIndex(t => t.WorkDate);
            e.HasIndex(t => t.IsDeleted);
            e.Property(t => t.ApprovalStatus).HasConversion<int>();
            e.Property(t => t.ChargeRateApplied).HasPrecision(18, 2);
            e.Property(t => t.GrossAmount).HasPrecision(18, 2);
            e.HasOne(t => t.Case)
                .WithMany(c => c.TimesheetEntries)
                .HasForeignKey(t => t.CaseId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(t => t.ApprovedBy)
                .WithMany()
                .HasForeignKey(t => t.ApprovedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.HasOne(t => t.Activity)
                .WithMany()
                .HasForeignKey(t => t.ActivityId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        });

        // ── TimesheetActivity ─────────────────────────────────────────────────
        builder.Entity<TimesheetActivity>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.Name).HasMaxLength(200).IsRequired();
        });

        // ── Service ───────────────────────────────────────────────────────────
        builder.Entity<Service>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.DefaultUnitPrice).HasPrecision(18, 2);
        });

        // ── Invoice ───────────────────────────────────────────────────────────
        builder.Entity<Invoice>(e =>
        {
            e.HasKey(i => i.Id);
            e.HasIndex(i => i.InvoiceNumber).IsUnique();
            e.HasIndex(i => i.CaseId);
            e.HasIndex(i => i.ClientId);
            e.HasIndex(i => i.Status);
            e.Property(i => i.InvoiceType).HasConversion<int>();
            e.Property(i => i.Status).HasConversion<int>();
            e.HasOne(i => i.Case)
                .WithMany(c => c.Invoices)
                .HasForeignKey(i => i.CaseId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Client)
                .WithMany()
                .HasForeignKey(i => i.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(i => i.SubTotal).HasPrecision(18, 2);
            e.Property(i => i.TaxRate).HasPrecision(5, 2);
            e.Property(i => i.TaxAmount).HasPrecision(18, 2);
            e.Property(i => i.TotalAmount).HasPrecision(18, 2);
            e.Property(i => i.AmountPaid).HasPrecision(18, 2);
            e.Property(i => i.BalanceDue).HasPrecision(18, 2);
        });

        // ── InvoiceLine ───────────────────────────────────────────────────────
        builder.Entity<InvoiceLine>(e =>
        {
            e.HasKey(l => l.Id);
            e.Property(l => l.LineType).HasConversion<int>();
            e.HasOne(l => l.Invoice)
                .WithMany(i => i.Lines)
                .HasForeignKey(l => l.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Service)
                .WithMany()
                .HasForeignKey(l => l.ServiceId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.Property(l => l.Quantity).HasPrecision(18, 4);
            e.Property(l => l.UnitPrice).HasPrecision(18, 2);
            e.Property(l => l.Discount).HasPrecision(18, 2);
            e.Property(l => l.LineTotal).HasPrecision(18, 2);
        });

        // ── InvoiceTimesheetLink ──────────────────────────────────────────────
        builder.Entity<InvoiceTimesheetLink>(e =>
        {
            e.HasKey(l => l.Id);
            e.HasOne(l => l.InvoiceLine)
                .WithMany(il => il.TimesheetLinks)
                .HasForeignKey(l => l.InvoiceLineId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.TimesheetEntry)
                .WithMany(t => t.InvoiceLinks)
                .HasForeignKey(l => l.TimesheetEntryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── Payment ───────────────────────────────────────────────────────────
        builder.Entity<Payment>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.PaymentMethod).HasConversion<int>();
            e.HasOne(p => p.Invoice)
                .WithMany(i => i.Payments)
                .HasForeignKey(p => p.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.CreatedBy)
                .WithMany()
                .HasForeignKey(p => p.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(p => p.Amount).HasPrecision(18, 2);
        });

        // ── Disbursement ──────────────────────────────────────────────────────
        builder.Entity<Disbursement>(e =>
        {
            e.HasKey(d => d.Id);
            e.HasOne(d => d.Case)
                .WithMany(c => c.Disbursements)
                .HasForeignKey(d => d.CaseId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.CreatedBy)
                .WithMany()
                .HasForeignKey(d => d.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.InvoiceLine)
                .WithMany()
                .HasForeignKey(d => d.InvoiceLineId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.Property(d => d.Amount).HasPrecision(18, 2);
        });

        // ── LibraryFolder ─────────────────────────────────────────────────────
        builder.Entity<LibraryFolder>(e =>
        {
            e.HasKey(f => f.Id);
            e.HasIndex(f => f.ParentFolderId);
            e.HasIndex(f => f.CaseId);
            e.Property(f => f.FolderScope).HasConversion<int>();
            e.HasOne(f => f.ParentFolder)
                .WithMany(f => f.SubFolders)
                .HasForeignKey(f => f.ParentFolderId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.HasOne(f => f.Case)
                .WithMany(c => c.LibraryFolders)
                .HasForeignKey(f => f.CaseId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        });

        // ── LibraryDocument ───────────────────────────────────────────────────
        builder.Entity<LibraryDocument>(e =>
        {
            e.HasKey(d => d.Id);
            e.HasIndex(d => d.FolderId);
            e.HasIndex(d => d.CaseId);
            e.HasOne(d => d.Folder)
                .WithMany(f => f.Documents)
                .HasForeignKey(d => d.FolderId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.Case)
                .WithMany()
                .HasForeignKey(d => d.CaseId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.HasOne(d => d.CreatedBy)
                .WithMany()
                .HasForeignKey(d => d.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── LibraryDocumentVersion ────────────────────────────────────────────
        builder.Entity<LibraryDocumentVersion>(e =>
        {
            e.HasKey(v => v.Id);
            e.HasOne(v => v.Document)
                .WithMany(d => d.Versions)
                .HasForeignKey(v => v.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(v => v.UploadedBy)
                .WithMany()
                .HasForeignKey(v => v.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── FolderPermission ──────────────────────────────────────────────────
        builder.Entity<FolderPermission>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.PrincipalType).HasConversion<int>();
            e.HasOne(p => p.Folder)
                .WithMany(f => f.Permissions)
                .HasForeignKey(p => p.FolderId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.HasOne(p => p.GrantedBy)
                .WithMany()
                .HasForeignKey(p => p.GrantedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── Notification ──────────────────────────────────────────────────────
        builder.Entity<Notification>(e =>
        {
            e.HasKey(n => n.Id);
            e.HasIndex(n => new { n.UserId, n.IsRead });
            e.Property(n => n.NotificationType).HasConversion<int>();
            e.HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ── EventLog ──────────────────────────────────────────────────────────
        builder.Entity<EventLog>(e =>
        {
            e.HasKey(l => l.Id);
            e.HasIndex(l => l.EventDate);
            e.HasIndex(l => l.UserId);
            e.HasIndex(l => l.Module);
            e.HasIndex(l => l.EventType);
            e.HasIndex(l => l.EntityId);
            e.Property(l => l.EventType).HasConversion<int>();
            e.Property(l => l.Module).HasConversion<int>();
            // No FK to Users — logs must survive user deletion
        });

        // ── Currency ──────────────────────────────────────────────────────────
        builder.Entity<Currency>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.Code).IsUnique();
        });

        // ── CalendarEvent ──────────────────────────────────────────────────────
        builder.Entity<CalendarEvent>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.Start);
            e.HasIndex(c => c.IsDeleted);
            e.Property(c => c.EventType).HasConversion<int>();
            e.HasOne(c => c.CreatedBy)
                .WithMany()
                .HasForeignKey(c => c.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Case)
                .WithMany()
                .HasForeignKey(c => c.CaseId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            e.HasOne(c => c.Client)
                .WithMany()
                .HasForeignKey(c => c.ClientId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        });
    }
}
