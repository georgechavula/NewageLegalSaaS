using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.Library;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Library;

namespace NewageLegal.Web.Controllers;

[Authorize]
public class DocumentsController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;

    public DocumentsController(
        TenantDbContext db,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment env)
    {
        _db = db;
        _userManager = userManager;
        _env = env;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(
        Guid? folderId, Guid? caseId, string? search)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var isManager = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Manager") || User.IsInRole("Director");

        if (!string.IsNullOrWhiteSpace(search))
            return await SearchDocuments(search, caseId);

        LibraryFolder? currentFolder = null;
        if (folderId.HasValue)
        {
            currentFolder = await _db.LibraryFolders
                .Include(f => f.ParentFolder)
                .FirstOrDefaultAsync(f => f.Id == folderId && !f.IsDeleted);

            if (currentFolder == null) return NotFound();

            if (!await CanAccessFolderAsync(currentFolder.Id, currentUserId))
                return Forbid();
        }

        var breadcrumbs = await BuildBreadcrumbsAsync(currentFolder);

        // Subfolders
        var subfoldersQuery = _db.LibraryFolders.Where(f => !f.IsDeleted);

        if (folderId.HasValue)
            subfoldersQuery = subfoldersQuery.Where(f => f.ParentFolderId == folderId);
        else if (caseId.HasValue)
            subfoldersQuery = subfoldersQuery.Where(f =>
                f.CaseId == caseId && f.ParentFolderId == null);
        else
            subfoldersQuery = subfoldersQuery.Where(f =>
                f.ParentFolderId == null && f.CaseId == null);

        var folders = await subfoldersQuery
            .OrderBy(f => f.SortOrder).ThenBy(f => f.Name)
            .Select(f => new FolderViewModel
            {
                Id = f.Id,
                Name = f.Name,
                DocumentCount = f.Documents.Count(d => !d.IsDeleted),
                SubFolderCount = f.SubFolders.Count(s => !s.IsDeleted),
                CreatedAt = f.CreatedAt,
                CreatedBy = _db.Users
                    .Where(u => u.Id == f.CreatedByUserId)
                    .Select(u => u.FirstName + " " + u.LastName)
                    .FirstOrDefault() ?? "System"
            }).ToListAsync();

        // Documents in current folder
        var documents = new List<DocumentViewModel>();
        if (folderId.HasValue)
        {
            documents = await _db.LibraryDocuments
                .Include(d => d.CreatedBy)
                .Where(d => d.FolderId == folderId && !d.IsDeleted)
                .OrderByDescending(d => d.CreatedAt)
                .Select(d => new DocumentViewModel
                {
                    Id = d.Id,
                    FileName = d.FileName,
                    MimeType = d.MimeType,
                    FileSizeBytes = d.FileSizeBytes,
                    Version = d.Version,
                    Description = d.Description,
                    Tags = d.Tags,
                    CaseNumber = d.Case != null ? d.Case.CaseNumber : null,
                    CreatedAt = d.CreatedAt,
                    CreatedBy = d.CreatedBy.FirstName + " " + d.CreatedBy.LastName
                }).ToListAsync();
        }

        var canUpload = isManager || (folderId.HasValue &&
            await HasFolderPermissionAsync(folderId.Value, currentUserId, "upload"));
        var canDelete = isManager || (folderId.HasValue &&
            await HasFolderPermissionAsync(folderId.Value, currentUserId, "delete"));

        string? caseNumber = null;
        if (caseId.HasValue)
        {
            var c = await _db.Cases.FindAsync(caseId.Value);
            caseNumber = c?.CaseNumber;
        }

        var vm = new LibraryIndexViewModel
        {
            CurrentFolderId = folderId,
            CurrentFolderName = currentFolder?.Name ??
                (caseId.HasValue ? caseNumber ?? "Case Library" : "Document Library"),
            CaseId = caseId,
            CaseNumber = caseNumber,
            Breadcrumbs = breadcrumbs,
            Folders = folders,
            Documents = documents,
            CanUpload = folderId == null ? isManager : canUpload,
            CanCreateFolder = isManager,
            CanDelete = canDelete
        };

        return View(vm);
    }

    // ── CREATE FOLDER ─────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateFolder(CreateFolderViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Folder name is required.";
            return RedirectToAction(nameof(Index),
                new { folderId = vm.ParentFolderId, caseId = vm.CaseId });
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        var scope = vm.CaseId.HasValue ? FolderScope.CaseFolder : FolderScope.GeneralLibrary;

        _db.LibraryFolders.Add(new LibraryFolder
        {
            Name = vm.Name.Trim(),
            ParentFolderId = vm.ParentFolderId,
            CaseId = vm.CaseId,
            FolderScope = scope,
            CreatedByUserId = userId,
            SortOrder = 99
        });

        await _db.SaveChangesAsync();
        await LogAsync(SystemModule.Library, EventType.Success, $"Folder created: {vm.Name}");

        TempData["Success"] = $"Folder '{vm.Name}' created.";
        return RedirectToAction(nameof(Index),
            new { folderId = vm.ParentFolderId, caseId = vm.CaseId });
    }

    // ── DELETE FOLDER ─────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager,Director")]
    public async Task<IActionResult> DeleteFolder(Guid id)
    {
        var folder = await _db.LibraryFolders
            .Include(f => f.Documents)
            .Include(f => f.SubFolders)
            .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);

        if (folder == null) return NotFound();

        if (folder.Documents.Any(d => !d.IsDeleted) ||
            folder.SubFolders.Any(s => !s.IsDeleted))
        {
            TempData["Error"] =
                "Cannot delete a folder that contains documents or subfolders.";
            return RedirectToAction(nameof(Index),
                new { folderId = folder.ParentFolderId, caseId = folder.CaseId });
        }

        folder.IsDeleted = true;
        folder.DeletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Library, EventType.Success,
            $"Folder deleted: {folder.Name}");

        TempData["Success"] = $"Folder '{folder.Name}' deleted.";
        return RedirectToAction(nameof(Index),
            new { folderId = folder.ParentFolderId, caseId = folder.CaseId });
    }

    // ── UPLOAD ────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(52428800)]
    public async Task<IActionResult> Upload(UploadDocumentViewModel vm)
    {
        if (!ModelState.IsValid || vm.File == null)
        {
            TempData["Error"] = "Please select a file to upload.";
            return RedirectToAction(nameof(Index),
                new { folderId = vm.FolderId, caseId = vm.CaseId });
        }

        if (vm.File.Length > 52428800)
        {
            TempData["Error"] = "File size cannot exceed 50 MB.";
            return RedirectToAction(nameof(Index),
                new { folderId = vm.FolderId, caseId = vm.CaseId });
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        // Build storage path
        var subFolder = vm.CaseId.HasValue
            ? Path.Combine("uploads", "cases", vm.CaseId.ToString()!)
            : Path.Combine("uploads", "general");

        var uploadsPath = Path.Combine(_env.WebRootPath, subFolder);
        Directory.CreateDirectory(uploadsPath);

        var storedFileName = $"{Guid.NewGuid()}{Path.GetExtension(vm.File.FileName)}";
        var filePath = Path.Combine(subFolder, storedFileName);
        var fullPath = Path.Combine(_env.WebRootPath, filePath);

        await using (var stream = new FileStream(fullPath, FileMode.Create))
            await vm.File.CopyToAsync(stream);

        // Check for existing document with same name (versioning)
        var existing = await _db.LibraryDocuments
            .FirstOrDefaultAsync(d =>
                d.FolderId == vm.FolderId &&
                d.FileName == vm.File.FileName &&
                !d.IsDeleted);

        if (existing != null)
        {
            // Save old version
            _db.LibraryDocumentVersions.Add(new LibraryDocumentVersion
            {
                DocumentId = existing.Id,
                Version = existing.Version,
                StoredFileName = existing.StoredFileName,
                FilePath = existing.FilePath,
                FileSizeBytes = existing.FileSizeBytes,
                UploadedAt = existing.CreatedAt,
                UploadedByUserId = existing.CreatedByUserId
            });

            existing.StoredFileName = storedFileName;
            existing.FilePath = filePath;
            existing.FileSizeBytes = vm.File.Length;
            existing.MimeType = vm.File.ContentType;
            existing.Version++;
            existing.Description = vm.Description ?? existing.Description;
            existing.Tags = vm.Tags ?? existing.Tags;
            existing.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            await LogAsync(SystemModule.Library, EventType.Success,
                $"Document updated (v{existing.Version}): {vm.File.FileName}",
                existing.Id, "LibraryDocument");

            TempData["Success"] =
                $"'{vm.File.FileName}' updated to version {existing.Version}.";
        }
        else
        {
            var doc = new LibraryDocument
            {
                FolderId = vm.FolderId,
                FileName = vm.File.FileName,
                StoredFileName = storedFileName,
                FilePath = filePath,
                MimeType = vm.File.ContentType,
                FileSizeBytes = vm.File.Length,
                Version = 1,
                Description = vm.Description,
                Tags = vm.Tags,
                CaseId = vm.CaseId,
                TaskId = vm.TaskId,
                CreatedByUserId = userId
            };

            _db.LibraryDocuments.Add(doc);
            await _db.SaveChangesAsync();

            await LogAsync(SystemModule.Library, EventType.Success,
                $"Document uploaded: {vm.File.FileName}", doc.Id, "LibraryDocument");

            TempData["Success"] = $"'{vm.File.FileName}' uploaded successfully.";
        }

        return RedirectToAction(nameof(Index),
            new { folderId = vm.FolderId, caseId = vm.CaseId });
    }

    // ── DOWNLOAD ──────────────────────────────────────────────────────────────
    public async Task<IActionResult> Download(Guid id)
    {
        var doc = await _db.LibraryDocuments
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

        if (doc == null) return NotFound();

        var fullPath = Path.Combine(_env.WebRootPath, doc.FilePath);
        if (!System.IO.File.Exists(fullPath))
        {
            TempData["Error"] = "File not found on disk.";
            return RedirectToAction(nameof(Index));
        }

        await LogAsync(SystemModule.Library, EventType.Success,
            $"Document downloaded: {doc.FileName}", id, "LibraryDocument");

        var bytes = await System.IO.File.ReadAllBytesAsync(fullPath);
        return File(bytes, doc.MimeType, doc.FileName);
    }

    // ── DELETE DOCUMENT ───────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDocument(Guid id)
    {
        var doc = await _db.LibraryDocuments
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

        if (doc == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        doc.IsDeleted = true;
        doc.DeletedAt = DateTime.UtcNow;
        doc.DeletedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Library, EventType.Success,
            $"Document deleted: {doc.FileName}", id, "LibraryDocument");

        TempData["Success"] = $"'{doc.FileName}' deleted.";
        return RedirectToAction(nameof(Index),
            new { folderId = doc.FolderId, caseId = doc.CaseId });
    }

    // ── VERSION HISTORY ───────────────────────────────────────────────────────
    public async Task<IActionResult> Versions(Guid id)
    {
        var doc = await _db.LibraryDocuments
            .Include(d => d.Versions).ThenInclude(v => v.UploadedBy)
            .Include(d => d.CreatedBy)
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

        if (doc == null) return NotFound();

        return Json(new
        {
            fileName = doc.FileName,
            currentVersion = doc.Version,
            versions = doc.Versions
                .OrderByDescending(v => v.Version)
                .Select(v => new
                {
                    version = v.Version,
                    uploadedAt = v.UploadedAt.ToString("dd MMM yyyy HH:mm"),
                    uploadedBy = v.UploadedBy.FirstName + " " + v.UploadedBy.LastName,
                    fileSizeBytes = v.FileSizeBytes
                })
        });
    }

    // ── MANAGE PERMISSIONS ────────────────────────────────────────────────────
    [Authorize(Roles = "SuperAdmin,Partner,Manager,Director")]
    public async Task<IActionResult> ManagePermissions(Guid id)
    {
        var folder = await _db.LibraryFolders
            .Include(f => f.Permissions).ThenInclude(p => p.User)
            .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);

        if (folder == null) return NotFound();

        ViewBag.FolderName = folder.Name;
        ViewBag.FolderId = id;
        ViewBag.Permissions = folder.Permissions.ToList();
        ViewBag.Users = await _db.Users
            .Where(u => u.IsActive && !u.IsDeleted)
            .OrderBy(u => u.FirstName)
            .Select(u => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
            {
                Value = u.Id.ToString(),
                Text = u.FirstName + " " + u.LastName
            }).ToListAsync();

        return View();
    }

    // ── SAVE PERMISSION ───────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager,Director")]
    public async Task<IActionResult> SavePermission(FolderPermissionViewModel vm)
    {
        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        _db.FolderPermissions.Add(new FolderPermission
        {
            FolderId = vm.FolderId,
            PrincipalType = vm.PrincipalType,
            UserId = vm.PrincipalType == PrincipalType.User ? vm.UserId : null,
            RoleName = vm.PrincipalType == PrincipalType.Role ? vm.RoleName : null,
            CanRead = vm.CanRead,
            CanUpload = vm.CanUpload,
            CanDelete = vm.CanDelete,
            GrantedByUserId = userId
        });

        await _db.SaveChangesAsync();

        TempData["Success"] = "Permission saved.";
        return RedirectToAction(nameof(ManagePermissions), new { id = vm.FolderId });
    }

    // ── DELETE PERMISSION ─────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Partner,Manager,Director")]
    public async Task<IActionResult> DeletePermission(Guid id, Guid folderId)
    {
        var perm = await _db.FolderPermissions.FindAsync(id);
        if (perm != null)
        {
            _db.FolderPermissions.Remove(perm);
            await _db.SaveChangesAsync();
        }

        TempData["Success"] = "Permission removed.";
        return RedirectToAction(nameof(ManagePermissions), new { id = folderId });
    }

    // ── SEARCH ────────────────────────────────────────────────────────────────
    private async Task<IActionResult> SearchDocuments(string search, Guid? caseId)
    {
        var query = _db.LibraryDocuments
            .Include(d => d.Folder)
            .Include(d => d.CreatedBy)
            .Where(d => !d.IsDeleted &&
                (d.FileName.Contains(search) ||
                 (d.Tags != null && d.Tags.Contains(search)) ||
                 (d.Description != null && d.Description.Contains(search))));

        if (caseId.HasValue)
            query = query.Where(d => d.CaseId == caseId);

        var results = await query
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new DocumentViewModel
            {
                Id = d.Id,
                FileName = d.FileName,
                MimeType = d.MimeType,
                FileSizeBytes = d.FileSizeBytes,
                Version = d.Version,
                Description = d.Description,
                Tags = d.Tags,
                CaseNumber = d.Case != null ? d.Case.CaseNumber : null,
                CreatedAt = d.CreatedAt,
                CreatedBy = d.CreatedBy.FirstName + " " + d.CreatedBy.LastName
            }).ToListAsync();

        var vm = new LibraryIndexViewModel
        {
            CurrentFolderName = $"Search: \"{search}\"",
            CaseId = caseId,
            Documents = results,
            CanUpload = false,
            CanCreateFolder = false,
            CanDelete = User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Director")
        };

        ViewBag.Search = search;
        return View("Index", vm);
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<List<BreadcrumbItem>> BuildBreadcrumbsAsync(
        LibraryFolder? folder)
    {
        var crumbs = new List<BreadcrumbItem>
        {
            new() { FolderId = null, Name = "Library" }
        };

        if (folder == null) return crumbs;

        var chain = new List<LibraryFolder>();
        var current = folder;

        while (current != null)
        {
            chain.Insert(0, current);
            current = current.ParentFolderId.HasValue
                ? await _db.LibraryFolders.FindAsync(current.ParentFolderId.Value)
                : null;
        }

        crumbs.AddRange(chain.Select(f => new BreadcrumbItem
        {
            FolderId = f.Id,
            Name = f.Name
        }));

        return crumbs;
    }

    private async Task<bool> CanAccessFolderAsync(Guid folderId, Guid userId)
    {
        if (User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
            User.IsInRole("Director"))
            return true;

        var perms = await _db.FolderPermissions
            .Where(p => p.FolderId == folderId).ToListAsync();

        if (!perms.Any()) return true; // No restrictions = open

        return perms.Any(p =>
            (p.PrincipalType == PrincipalType.User &&
             p.UserId == userId && p.CanRead) ||
            (p.PrincipalType == PrincipalType.Role &&
             User.IsInRole(p.RoleName ?? "") && p.CanRead));
    }

    private async Task<bool> HasFolderPermissionAsync(
        Guid folderId, Guid userId, string permission)
    {
        if (User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
            User.IsInRole("Director"))
            return true;

        var perms = await _db.FolderPermissions
            .Where(p => p.FolderId == folderId).ToListAsync();

        if (!perms.Any()) return User.IsInRole("Manager");

        return perms.Any(p =>
        {
            var matches =
                (p.PrincipalType == PrincipalType.User && p.UserId == userId) ||
                (p.PrincipalType == PrincipalType.Role &&
                 User.IsInRole(p.RoleName ?? ""));

            return matches && permission switch
            {
                "upload" => p.CanUpload,
                "delete" => p.CanDelete,
                _ => p.CanRead
            };
        });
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
