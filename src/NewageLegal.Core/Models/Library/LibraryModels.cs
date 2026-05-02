using NewageLegal.Core.Models.Core;
using NewageLegal.Core.Models.Identity;

namespace NewageLegal.Core.Models.Library;

public class LibraryFolder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public Guid? ParentFolderId { get; set; }
    public Guid? CaseId { get; set; }
    public FolderScope FolderScope { get; set; } = FolderScope.GeneralLibrary;
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAt { get; set; }

    // Navigation
    public LibraryFolder? ParentFolder { get; set; }
    public Case? Case { get; set; }
    public ICollection<LibraryFolder> SubFolders { get; set; } = new List<LibraryFolder>();
    public ICollection<LibraryDocument> Documents { get; set; } = new List<LibraryDocument>();
    public ICollection<FolderPermission> Permissions { get; set; } = new List<FolderPermission>();
}

public enum FolderScope { CaseFolder = 0, GeneralLibrary = 1, SystemFolder = 2 }

// ─────────────────────────────────────────────────────────────────────────────

public class LibraryDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FolderId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public int Version { get; set; } = 1;
    public string? Description { get; set; }
    public Guid? CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? TimesheetEntryId { get; set; }
    public string? Tags { get; set; }
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public LibraryFolder Folder { get; set; } = null!;
    public Case? Case { get; set; }
    public ApplicationUser CreatedBy { get; set; } = null!;
    public ICollection<LibraryDocumentVersion> Versions { get; set; } = new List<LibraryDocumentVersion>();
}

// ─────────────────────────────────────────────────────────────────────────────

public class LibraryDocumentVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public int Version { get; set; }
    public string StoredFileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public Guid UploadedByUserId { get; set; }

    // Navigation
    public LibraryDocument Document { get; set; } = null!;
    public ApplicationUser UploadedBy { get; set; } = null!;
}

// ─────────────────────────────────────────────────────────────────────────────

public class FolderPermission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FolderId { get; set; }
    public PrincipalType PrincipalType { get; set; }
    public Guid? UserId { get; set; }
    public string? RoleName { get; set; }
    public bool CanRead { get; set; } = true;
    public bool CanUpload { get; set; } = false;
    public bool CanDelete { get; set; } = false;
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;
    public Guid GrantedByUserId { get; set; }

    // Navigation
    public LibraryFolder Folder { get; set; } = null!;
    public ApplicationUser? User { get; set; }
    public ApplicationUser GrantedBy { get; set; } = null!;
}

public enum PrincipalType { User = 0, Role = 1 }
