using Microsoft.AspNetCore.Http;
using NewageLegal.Core.Models.Library;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Library;

// ── Index ─────────────────────────────────────────────────────────────────────
public class LibraryIndexViewModel
{
    public Guid? CurrentFolderId { get; set; }
    public string CurrentFolderName { get; set; } = "Library";
    public Guid? CaseId { get; set; }
    public string? CaseNumber { get; set; }
    public List<BreadcrumbItem> Breadcrumbs { get; set; } = new();
    public List<FolderViewModel> Folders { get; set; } = new();
    public List<DocumentViewModel> Documents { get; set; } = new();
    public bool CanUpload { get; set; }
    public bool CanCreateFolder { get; set; }
    public bool CanDelete { get; set; }
}

public class BreadcrumbItem
{
    public Guid? FolderId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class FolderViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DocumentCount { get; set; }
    public int SubFolderCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public class DocumentViewModel
{
    public Guid Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string FileSizeFormatted => FileSizeBytes switch
    {
        < 1024 => $"{FileSizeBytes} B",
        < 1048576 => $"{FileSizeBytes / 1024.0:F1} KB",
        _ => $"{FileSizeBytes / 1048576.0:F1} MB"
    };
    public int Version { get; set; }
    public string? Description { get; set; }
    public string? Tags { get; set; }
    public string? CaseNumber { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public string FileIcon => MimeType switch
    {
        "application/pdf" => "bxs-file-pdf",
        var m when m.StartsWith("image/") => "bxs-image",
        var m when m.Contains("word") => "bxs-file-doc",
        var m when m.Contains("excel") || m.Contains("spreadsheet") => "bxs-spreadsheet",
        var m when m.Contains("zip") || m.Contains("compressed") => "bxs-file-archive",
        _ => "bxs-file"
    };
}

// ── Upload ────────────────────────────────────────────────────────────────────
public class UploadDocumentViewModel
{
    [Required]
    public Guid FolderId { get; set; }

    public Guid? CaseId { get; set; }
    public Guid? TaskId { get; set; }

    [Required]
    public IFormFile File { get; set; } = null!;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? Tags { get; set; }
}

// ── Create Folder ─────────────────────────────────────────────────────────────
public class CreateFolderViewModel
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;
    public Guid? ParentFolderId { get; set; }
    public Guid? CaseId { get; set; }
}

// ── Folder Permission ─────────────────────────────────────────────────────────
public class FolderPermissionViewModel
{
    public Guid FolderId { get; set; }
    public PrincipalType PrincipalType { get; set; }
    public Guid? UserId { get; set; }
    public string? RoleName { get; set; }
    public bool CanRead { get; set; } = true;
    public bool CanUpload { get; set; }
    public bool CanDelete { get; set; }
}
