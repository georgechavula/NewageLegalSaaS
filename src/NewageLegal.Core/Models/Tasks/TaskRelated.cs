using NewageLegal.Core.Models.Identity;

namespace NewageLegal.Core.Models.Tasks;

public class TaskAssignee
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public Guid UserId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public Guid AssignedByUserId { get; set; }

    // Navigation
    public TaskItem Task { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}

public class TaskComment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public string Comment { get; set; } = string.Empty;
    public bool IsDeleted { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public TaskItem Task { get; set; } = null!;
    public ApplicationUser CreatedBy { get; set; } = null!;
}
