namespace NewageLegal.Core.Models.Tasks;

public class TaskStatus
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#6c757d";
    public int SortOrder { get; set; }
    public bool IsCompletedState { get; set; } = false;

    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
}

public class TaskPriority
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#6c757d";
    public int SortOrder { get; set; }

    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
}
