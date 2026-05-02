using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Core.Models.Tasks;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Tasks;
using TaskItem = NewageLegal.Core.Models.Tasks.TaskItem;
using TaskStatus = NewageLegal.Core.Models.Tasks.TaskStatus;

namespace NewageLegal.Web.Controllers;

[Authorize]
public class TasksController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TasksController(TenantDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // ── INDEX ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index(
        Guid? caseId, string? status, string? priority,
        string? scope, string? mine)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var query = _db.Tasks
            .Include(t => t.TaskStatus)
            .Include(t => t.TaskPriority)
            .Include(t => t.Case)
            .Include(t => t.Assignees).ThenInclude(a => a.User)
            .Where(t => !t.IsDeleted && t.ParentTaskId == null)
            .AsQueryable();

        if (caseId.HasValue)
            query = query.Where(t => t.CaseId == caseId);

        if (!string.IsNullOrWhiteSpace(scope) &&
            Enum.TryParse<TaskScope>(scope, out var taskScope))
            query = query.Where(t => t.TaskScope == taskScope);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(t => t.TaskStatus.Name == status);

        if (!string.IsNullOrWhiteSpace(priority))
            query = query.Where(t => t.TaskPriority.Name == priority);

        if (mine == "true")
            query = query.Where(t =>
                t.Assignees.Any(a => a.UserId == currentUserId));

        var tasks = await query
            .OrderBy(t => t.DueDate.HasValue ? 0 : 1)
            .ThenBy(t => t.DueDate)
            .ThenByDescending(t => t.CreatedAt)
            .ToListAsync();

        var vm = tasks.Select(t => new TaskListViewModel
        {
            Id = t.Id,
            Title = t.Title,
            Scope = t.TaskScope.ToString(),
            CaseId = t.CaseId,
            CaseNumber = t.Case?.CaseNumber,
            CaseTitle = t.Case?.Title,
            Status = t.TaskStatus.Name,
            StatusColor = t.TaskStatus.ColorHex,
            Priority = t.TaskPriority.Name,
            PriorityColor = t.TaskPriority.ColorHex,
            DueDate = t.DueDate,
            IsOverdue = t.DueDate.HasValue &&
                t.DueDate.Value < DateTime.UtcNow &&
                !t.TaskStatus.IsCompletedState,
            CreatedAt = t.CreatedAt,
            AssigneeInitials = t.Assignees
                .Select(a => a.User.Initials ??
                    (a.User.FirstName?.Length > 0 ? a.User.FirstName[..1] : "?"))
                .ToList()
        }).ToList();

        ViewBag.CaseId = caseId;
        ViewBag.Scope = scope;
        ViewBag.Status = status;
        ViewBag.Priority = priority;
        ViewBag.Mine = mine;
        ViewBag.TotalCount = vm.Count;
        ViewBag.Statuses = await _db.TaskStatuses.OrderBy(s => s.SortOrder).ToListAsync();
        ViewBag.Priorities = await _db.TaskPriorities.OrderBy(p => p.SortOrder).ToListAsync();

        if (caseId.HasValue)
        {
            var c = await _db.Cases.FirstOrDefaultAsync(c => c.Id == caseId);
            ViewBag.CaseNumber = c?.CaseNumber;
            ViewBag.CaseTitle = c?.Title;
        }

        return View(vm);
    }

    // ── DETAIL ────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Detail(Guid id)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);

        var task = await _db.Tasks
            .Include(t => t.TaskStatus)
            .Include(t => t.TaskPriority)
            .Include(t => t.Case)
            .Include(t => t.ParentTask)
            .Include(t => t.Assignees).ThenInclude(a => a.User)
            .Include(t => t.Comments.Where(c => !c.IsDeleted))
                .ThenInclude(c => c.CreatedBy)
            .Include(t => t.SubTasks.Where(s => !s.IsDeleted))
                .ThenInclude(s => s.TaskStatus)
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (task == null) return NotFound();

        var createdBy = await _db.Users.FindAsync(task.CreatedByUserId);

        var vm = new TaskDetailViewModel
        {
            Id = task.Id,
            Title = task.Title,
            Description = task.Description,
            Scope = task.TaskScope.ToString(),
            CaseId = task.CaseId,
            CaseNumber = task.Case?.CaseNumber,
            CaseTitle = task.Case?.Title,
            Status = task.TaskStatus.Name,
            StatusColor = task.TaskStatus.ColorHex,
            Priority = task.TaskPriority.Name,
            PriorityColor = task.TaskPriority.ColorHex,
            DueDate = task.DueDate,
            ReminderAt = task.ReminderAt,
            EstimatedMinutes = task.EstimatedMinutes,
            ActualMinutes = task.ActualMinutes,
            IsOverdue = task.DueDate.HasValue &&
                task.DueDate.Value < DateTime.UtcNow &&
                !task.TaskStatus.IsCompletedState,
            CreatedAt = task.CreatedAt,
            CreatedBy = createdBy != null
                ? $"{createdBy.FirstName} {createdBy.LastName}".Trim()
                : "Unknown",
            ParentTaskId = task.ParentTaskId,
            ParentTaskTitle = task.ParentTask?.Title,
            AvailableStatuses = await _db.TaskStatuses
                .OrderBy(s => s.SortOrder).ToListAsync(),
            Assignees = task.Assignees.Select(a => new TaskAssigneeViewModel
            {
                UserId = a.UserId,
                FullName = $"{a.User.FirstName} {a.User.LastName}".Trim(),
                Initials = a.User.Initials ??
                    (a.User.FirstName?.Length > 0 ? a.User.FirstName[..1] : "?")
            }).ToList(),
            Comments = task.Comments
                .OrderBy(c => c.CreatedAt)
                .Select(c => new TaskCommentViewModel
                {
                    Id = c.Id,
                    Comment = c.Comment,
                    AuthorName = $"{c.CreatedBy.FirstName} {c.CreatedBy.LastName}".Trim(),
                    AuthorInitials = c.CreatedBy.Initials ??
                        (c.CreatedBy.FirstName?.Length > 0 ? c.CreatedBy.FirstName[..1] : "?"),
                    CreatedAt = c.CreatedAt,
                    CanDelete = c.CreatedByUserId == currentUserId ||
                        User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
                        User.IsInRole("Director")
                }).ToList(),
            SubTasks = task.SubTasks.Select(s => new TaskSubTaskViewModel
            {
                Id = s.Id,
                Title = s.Title,
                Status = s.TaskStatus.Name,
                StatusColor = s.TaskStatus.ColorHex,
                IsCompleted = s.TaskStatus.IsCompletedState
            }).ToList()
        };

        return View(vm);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Create(Guid? caseId, Guid? parentTaskId)
    {
        var vm = await BuildFormViewModelAsync();
        if (caseId.HasValue)
        {
            vm.CaseId = caseId;
            vm.TaskScope = TaskScope.CaseTask;
        }
        if (parentTaskId.HasValue)
            vm.ParentTaskId = parentTaskId;

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TaskFormViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm = await BuildFormViewModelAsync(vm);
            return View(vm);
        }

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        var task = new TaskItem
        {
            Title = vm.Title,
            Description = vm.Description,
            TaskScope = vm.TaskScope,
            CaseId = vm.TaskScope == TaskScope.CaseTask ? vm.CaseId : null,
            TaskStatusId = vm.TaskStatusId,
            TaskPriorityId = vm.TaskPriorityId,
            DueDate = vm.DueDate,
            ReminderAt = vm.ReminderAt,
            EstimatedMinutes = vm.EstimatedMinutes,
            ParentTaskId = vm.ParentTaskId,
            CreatedByUserId = userId,
            UpdatedByUserId = userId
        };

        _db.Tasks.Add(task);
        await _db.SaveChangesAsync();

        // Add assignees
        var assigneeIds = vm.AssigneeIds.Any() ? vm.AssigneeIds : new List<Guid> { userId };
        foreach (var assigneeId in assigneeIds)
        {
            _db.TaskAssignees.Add(new TaskAssignee
            {
                TaskId = task.Id,
                UserId = assigneeId,
                AssignedByUserId = userId
            });
        }
        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Tasks, EventType.Success,
            $"Task created: {task.Title}", task.Id, "Task");

        TempData["Success"] = "Task created successfully.";

        if (vm.CaseId.HasValue)
            return RedirectToAction("Detail", "Cases", new { id = vm.CaseId });

        return RedirectToAction(nameof(Detail), new { id = task.Id });
    }

    // ── EDIT ──────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var task = await _db.Tasks
            .Include(t => t.Assignees)
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (task == null) return NotFound();

        var existing = new TaskFormViewModel
        {
            Id = task.Id,
            Title = task.Title,
            Description = task.Description,
            TaskScope = task.TaskScope,
            CaseId = task.CaseId,
            TaskStatusId = task.TaskStatusId,
            TaskPriorityId = task.TaskPriorityId,
            DueDate = task.DueDate,
            ReminderAt = task.ReminderAt,
            EstimatedMinutes = task.EstimatedMinutes,
            ParentTaskId = task.ParentTaskId,
            AssigneeIds = task.Assignees.Select(a => a.UserId).ToList()
        };

        var vm = await BuildFormViewModelAsync(existing);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, TaskFormViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm = await BuildFormViewModelAsync(vm);
            return View(vm);
        }

        var task = await _db.Tasks
            .Include(t => t.Assignees)
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

        if (task == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        task.Title = vm.Title;
        task.Description = vm.Description;
        task.TaskScope = vm.TaskScope;
        task.CaseId = vm.TaskScope == TaskScope.CaseTask ? vm.CaseId : null;
        task.TaskStatusId = vm.TaskStatusId;
        task.TaskPriorityId = vm.TaskPriorityId;
        task.DueDate = vm.DueDate;
        task.ReminderAt = vm.ReminderAt;
        task.EstimatedMinutes = vm.EstimatedMinutes;
        task.ParentTaskId = vm.ParentTaskId;
        task.UpdatedAt = DateTime.UtcNow;
        task.UpdatedByUserId = userId;

        // Replace assignees
        _db.TaskAssignees.RemoveRange(task.Assignees);
        foreach (var assigneeId in vm.AssigneeIds)
        {
            _db.TaskAssignees.Add(new TaskAssignee
            {
                TaskId = task.Id,
                UserId = assigneeId,
                AssignedByUserId = userId
            });
        }

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Tasks, EventType.Success,
            $"Task updated: {task.Title}", id, "Task");

        TempData["Success"] = "Task updated successfully.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── UPDATE STATUS ─────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(Guid id, int statusId, string? returnUrl)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        task.TaskStatusId = statusId;
        task.UpdatedAt = DateTime.UtcNow;
        task.UpdatedByUserId = userId;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Task status updated.";

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── DELETE ────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, Guid? caseId)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return NotFound();

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        task.IsDeleted = true;
        task.DeletedAt = DateTime.UtcNow;
        task.DeletedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.Tasks, EventType.Success,
            $"Task deleted: {task.Title}", id, "Task");

        TempData["Success"] = "Task deleted.";

        if (caseId.HasValue)
            return RedirectToAction("Detail", "Cases", new { id = caseId });

        return RedirectToAction(nameof(Index));
    }

    // ── ADD COMMENT ───────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(Guid taskId, string comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
            return RedirectToAction(nameof(Detail), new { id = taskId });

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        _db.TaskComments.Add(new TaskComment
        {
            TaskId = taskId,
            Comment = comment.Trim(),
            CreatedByUserId = userId
        });

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Detail), new { id = taskId });
    }

    // ── DELETE COMMENT ────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(Guid id, Guid taskId)
    {
        var currentUserId = Guid.Parse(_userManager.GetUserId(User)!);
        var comment = await _db.TaskComments.FindAsync(id);

        if (comment != null &&
            (comment.CreatedByUserId == currentUserId ||
             User.IsInRole("SuperAdmin") || User.IsInRole("Partner") ||
             User.IsInRole("Director")))
        {
            comment.IsDeleted = true;
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Detail), new { id = taskId });
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<TaskFormViewModel> BuildFormViewModelAsync(
        TaskFormViewModel? existing = null)
    {
        var vm = existing ?? new TaskFormViewModel();

        vm.Cases = await _db.Cases
            .Where(c => !c.IsDeleted)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.CaseNumber + " — " + c.Title
            }).ToListAsync();

        vm.TaskStatuses = await _db.TaskStatuses
            .OrderBy(s => s.SortOrder)
            .Select(s => new SelectListItem
            {
                Value = s.Id.ToString(),
                Text = s.Name
            }).ToListAsync();

        vm.TaskPriorities = await _db.TaskPriorities
            .OrderBy(p => p.SortOrder)
            .Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = p.Name
            }).ToListAsync();

        vm.Users = await _db.Users
            .Where(u => u.IsActive && !u.IsDeleted)
            .OrderBy(u => u.FirstName)
            .Select(u => new SelectListItem
            {
                Value = u.Id.ToString(),
                Text = u.FirstName + " " + u.LastName
            }).ToListAsync();

        var excludedId = existing?.Id ?? Guid.Empty;
        vm.ParentTasks = await _db.Tasks
            .Where(t => !t.IsDeleted && t.ParentTaskId == null &&
                (excludedId == Guid.Empty || t.Id != excludedId))
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new SelectListItem
            {
                Value = t.Id.ToString(),
                Text = (t.Case != null ? t.Case.CaseNumber + " — " : "") + t.Title
            }).ToListAsync();

        // Set defaults for new tasks
        if (vm.TaskStatusId == 0)
        {
            var first = await _db.TaskStatuses.OrderBy(s => s.SortOrder).FirstOrDefaultAsync();
            if (first != null) vm.TaskStatusId = first.Id;
        }

        if (vm.TaskPriorityId == 0)
        {
            var normal = await _db.TaskPriorities.FirstOrDefaultAsync(p => p.Name == "Normal")
                ?? await _db.TaskPriorities.OrderBy(p => p.SortOrder).FirstOrDefaultAsync();
            if (normal != null) vm.TaskPriorityId = normal.Id;
        }

        return vm;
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
