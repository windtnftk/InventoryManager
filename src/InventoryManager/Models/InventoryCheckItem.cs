namespace InventoryManager.Models;

public sealed class InventoryCheckItem
{
    public int Id { get; set; }
    public int InventoryCheckId { get; set; }
    public int ItemId { get; set; }

    public string? SpCodeSnapshot { get; set; }
    public string NameSnapshot { get; set; } = string.Empty;
    public string? SpecificationSnapshot { get; set; }
    public string UnitSnapshot { get; set; } = string.Empty;
    public string? CategorySnapshot { get; set; }
    public int TargetQuantitySnapshot { get; set; }

    public int StockQuantity { get; set; }
    public int PurchaseQuantity { get; set; }

    public InventoryCheck? InventoryCheck { get; set; }
    public Item? Item { get; set; }

    public string DisplaySpCode => ItemDisplay.FormatSpCode(SpCodeSnapshot);
}
