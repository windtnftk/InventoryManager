using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManager.Models;

public sealed class Item
{
    public int Id { get; set; }
    public string PartCode { get; set; } = string.Empty;
    public string? SpCode { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Specification { get; set; }
    public string Unit { get; set; } = string.Empty;
    public int TargetQuantity { get; set; }
    public string? Category { get; set; }
    public string? Note { get; set; }
    public bool IsCritical { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [NotMapped]
    public string DisplaySpCode => ItemDisplay.FormatSpCode(SpCode);

    [NotMapped]
    public string DisplayCriticalStatus => IsCritical ? "\u2605" : string.Empty;

    [NotMapped]
    public int? LatestStockQuantity { get; set; }

    [NotMapped]
    public int? LatestPurchaseQuantity { get; set; }

    [NotMapped]
    public DateTime? LatestCheckDate { get; set; }

    [NotMapped]
    public string DisplayLatestStockQuantity => LatestStockQuantity?.ToString() ?? string.Empty;

    [NotMapped]
    public string DisplayLatestPurchaseQuantity => LatestPurchaseQuantity?.ToString() ?? string.Empty;

    [NotMapped]
    public string DisplayLatestCheckDate => LatestCheckDate?.ToString("yyyy-MM-dd") ?? string.Empty;
}

public static class ItemDisplay
{
    public static string FormatSpCode(string? spCode)
    {
        if (string.IsNullOrWhiteSpace(spCode))
        {
            return string.Empty;
        }

        var normalized = spCode.Trim();
        if (normalized.StartsWith("SP", StringComparison.OrdinalIgnoreCase))
        {
            return normalized;
        }

        return normalized.All(char.IsDigit) ? $"SP{normalized}" : normalized;
    }
}
