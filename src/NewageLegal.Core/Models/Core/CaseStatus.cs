namespace NewageLegal.Core.Models.Core;

public class CaseStatus
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#6c757d";
    public bool IsDefault { get; set; } = false;
    public int SortOrder { get; set; }

    public ICollection<Case> Cases { get; set; } = new List<Case>();
}
