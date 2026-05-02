namespace NewageLegal.Core.Models.SystemLogs;

public class Currency
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;      // MWK, USD, GBP
    public string Name { get; set; } = string.Empty;      // Malawian Kwacha
    public string Symbol { get; set; } = string.Empty;    // MK, $, £
    public string SymbolPosition { get; set; } = "before"; // before or after
    public int DecimalPlaces { get; set; } = 2;
    public bool IsActive { get; set; } = true;
}
