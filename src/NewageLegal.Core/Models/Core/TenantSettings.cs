using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NewageLegal.Core.Models.Core;

public class TenantSettings
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; } = 1;
    public string FirmName { get; set; } = string.Empty;
    public string? LogoPath { get; set; }
    public string? PrimaryColor { get; set; }
    public string DefaultCurrency { get; set; } = "MWK";
    public string TaxLabel { get; set; } = "VAT";
    public decimal TaxRate { get; set; } = 0;
    public string InvoicePrefix { get; set; } = "INV-";
    public int InvoiceNextNumber { get; set; } = 1;
    public string TimeZone { get; set; } = "Africa/Blantyre";
    public bool BillingEnabled { get; set; } = true;
    public decimal LevyRate { get; set; } = 0;
    public string LevyLabel { get; set; } = "Levy";
    public bool LevyEnabled { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
