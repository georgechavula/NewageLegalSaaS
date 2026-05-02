namespace NewageLegal.Core.Models.Core;

public class PracticeArea
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<Case> Cases { get; set; } = new List<Case>();
}
