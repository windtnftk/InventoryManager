namespace InventoryManager.Models;

public sealed class Item
{
    public int Id { get; set; }
    public string PartCode { get; set; } = string.Empty;
    public string SpCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Specification { get; set; }
    public string Unit { get; set; } = string.Empty;
    public decimal TargetQuantity { get; set; }
    public string? Category { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
