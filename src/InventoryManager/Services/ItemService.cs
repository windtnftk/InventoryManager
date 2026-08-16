using InventoryManager.Data;
using InventoryManager.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Services;

public sealed class ItemService
{
    private readonly Func<InventoryDbContext> _contextFactory;

    public ItemService()
        : this(() => new InventoryDbContext())
    {
    }

    public ItemService(Func<InventoryDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public IReadOnlyList<Item> GetActiveItems()
    {
        using var db = _contextFactory();

        return db.Items
            .AsNoTracking()
            .Where(item => item.IsActive)
            .OrderBy(item => item.PartCode)
            .ThenBy(item => item.Name)
            .ToList();
    }

    public Item AddItem(Item item)
    {
        Validate(item);

        using var db = _contextFactory();
        var now = DateTime.UtcNow;
        var newItem = CopyEditableFields(item);
        newItem.IsActive = true;
        newItem.CreatedAt = now;
        newItem.UpdatedAt = now;

        db.Items.Add(newItem);
        db.SaveChanges();

        return newItem;
    }

    public void UpdateItem(int itemId, Item changes)
    {
        Validate(changes);

        using var db = _contextFactory();
        var existing = db.Items.FirstOrDefault(item => item.Id == itemId && item.IsActive);
        if (existing is null)
        {
            throw new InvalidOperationException("Selected item could not be found.");
        }

        existing.PartCode = changes.PartCode.Trim();
        existing.SpCode = changes.SpCode.Trim();
        existing.Name = changes.Name.Trim();
        existing.Specification = NormalizeOptional(changes.Specification);
        existing.Unit = changes.Unit.Trim();
        existing.TargetQuantity = changes.TargetQuantity;
        existing.Category = NormalizeOptional(changes.Category);
        existing.Note = NormalizeOptional(changes.Note);
        existing.UpdatedAt = GetNextTimestamp(existing.UpdatedAt);

        db.SaveChanges();
    }

    public void DeactivateItem(int itemId)
    {
        using var db = _contextFactory();
        var existing = db.Items.FirstOrDefault(item => item.Id == itemId && item.IsActive);
        if (existing is null)
        {
            throw new InvalidOperationException("Selected item could not be found.");
        }

        existing.IsActive = false;
        existing.UpdatedAt = GetNextTimestamp(existing.UpdatedAt);

        db.SaveChanges();
    }

    public static void Validate(Item item)
    {
        if (string.IsNullOrWhiteSpace(item.PartCode))
        {
            throw new ArgumentException("Part Code is required.", nameof(item));
        }

        if (string.IsNullOrWhiteSpace(item.Name))
        {
            throw new ArgumentException("Name is required.", nameof(item));
        }

        if (item.TargetQuantity < 0 || item.TargetQuantity != decimal.Truncate(item.TargetQuantity))
        {
            throw new ArgumentException("Target Quantity must be an integer greater than or equal to 0.", nameof(item));
        }
    }

    private static Item CopyEditableFields(Item item)
    {
        return new Item
        {
            PartCode = item.PartCode.Trim(),
            SpCode = item.SpCode.Trim(),
            Name = item.Name.Trim(),
            Specification = NormalizeOptional(item.Specification),
            Unit = item.Unit.Trim(),
            TargetQuantity = item.TargetQuantity,
            Category = NormalizeOptional(item.Category),
            Note = NormalizeOptional(item.Note)
        };
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static DateTime GetNextTimestamp(DateTime previous)
    {
        var now = DateTime.UtcNow;
        return now > previous ? now : previous.AddTicks(1);
    }
}
