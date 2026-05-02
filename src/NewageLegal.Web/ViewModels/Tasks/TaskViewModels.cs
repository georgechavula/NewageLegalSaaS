using Microsoft.AspNetCore.Mvc.Rendering;
using NewageLegal.Core.Models.Tasks;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Tasks;

// ── List ──────────────────────────────────────────────────────────────────────
public class TaskListViewModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public Guid? CaseId { get; set; }
    public string? CaseNumber { get; set; }
    public string? CaseTitle { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusColor { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string PriorityColor { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public bool IsOverdue { get; set; }
    public List<string> AssigneeInitials { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}

// ── Form (Create + Edit) ──────────────────────────────────────────────────────
public class TaskFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Title is required")]
    [MaxLength(500)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    [Required]
    [Display(Name = "Scope")]
    public TaskScope TaskScope { get; set; } = TaskScope.CaseTask;

    [Display(Name = "Case")]
    public Guid? CaseId { get; set; }

    [Required]
    [Display(Name = "Status")]
    public int TaskStatusId { get; set; }

    [Required]
    [Display(Name = "Priority")]
    public int TaskPriorityId { get; set; }

    [Display(Name = "Due Date")]
    public DateTime? DueDate { get; set; }

    [Display(Name = "Reminder")]
    public DateTime? ReminderAt { get; set; }

    [Display(Name = "Estimated Minutes")]
    public int? EstimatedMinutes { get; set; }

    [Display(Name = "Parent Task")]
    public Guid? ParentTaskId { get; set; }

    public List<Guid> AssigneeIds { get; set; } = new();

    // Dropdowns
    public List<SelectListItem> Cases { get; set; } = new();
    public List<SelectListItem> TaskStatuses { get; set; } = new();
    public List<SelectListItem> TaskPriorities { get; set; } = new();
    public List<SelectListItem> Users { get; set; } = new();
    public List<SelectListItem> ParentTasks { get; set; } = new();
}

// ── Detail ────────────────────────────────────────────────────────────────────
public class TaskDetailViewModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Scope { get; set; } = string.Empty;
    public Guid? CaseId { get; set; }
    public string? CaseNumber { get; set; }
    public string? CaseTitle { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusColor { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string PriorityColor { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public DateTime? ReminderAt { get; set; }
    public int? EstimatedMinutes { get; set; }
    public int? ActualMinutes { get; set; }
    public bool IsOverdue { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public Guid? ParentTaskId { get; set; }
    public string? ParentTaskTitle { get; set; }

    public List<TaskAssigneeViewModel> Assignees { get; set; } = new();
    public List<TaskCommentViewModel> Comments { get; set; } = new();
    public List<TaskSubTaskViewModel> SubTasks { get; set; } = new();
    public List<NewageLegal.Core.Models.Tasks.TaskStatus> AvailableStatuses { get; set; } = new();
}

public class TaskAssigneeViewModel
{
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Initials { get; set; } = string.Empty;
}

public class TaskCommentViewModel
{
    public Guid Id { get; set; }
    public string Comment { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorInitials { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool CanDelete { get; set; }
}

public class TaskSubTaskViewModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusColor { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
}
