using NewageLegal.Core.Models.Identity;

namespace NewageLegal.Core.Models.Tasks;

public class TaskItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public TaskScope TaskScope { get; set; } = TaskScope.CaseTask;
    public Guid? CaseId { get; set; }
    public int TaskStatusId { get; set; }
    public int TaskPriorityId { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? ReminderAt { get; set; }
    public int? EstimatedMinutes { get; set; }
    public int? ActualMinutes { get; set; }
    public Guid? ParentTaskId { get; set; }
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedByUserId { get; set; }

    // Navigation
    public Core.Case? Case { get; set; }
    public TaskStatus TaskStatus { get; set; } = null!;
    public TaskPriority TaskPriority { get; set; } = null!;
    public TaskItem? ParentTask { get; set; }
    public ICollection<TaskItem> SubTasks { get; set; } = new List<TaskItem>();
    public ICollection<TaskAssignee> Assignees { get; set; } = new List<TaskAssignee>();
    public ICollection<TaskComment> Comments { get; set; } = new List<TaskComment>();
}

public enum TaskScope { CaseTask = 0, FirmAdminTask = 1 }
