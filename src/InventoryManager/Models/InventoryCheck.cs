namespace InventoryManager.Models;

public sealed class InventoryCheck
{
    public int Id { get; set; }
    public DateTime CheckDate { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<InventoryCheckItem> Items { get; set; } = new List<InventoryCheckItem>();
}
