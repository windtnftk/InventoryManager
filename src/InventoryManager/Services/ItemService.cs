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

    public IReadOnlyList<Item> GetActiveItems(
        string? spCode = null,
        string? name = null,
        string? specification = null,
        string? category = null,
        bool prioritizeCritical = true)
    {
        using var db = _contextFactory();
        var normalizedSpCode = NormalizeSpCodeForSearch(spCode);
        var normalizedName = NormalizeOptional(name);
        var normalizedSpecification = NormalizeOptional(specification);
        var normalizedCategory = NormalizeOptional(category);

        var query = db.Items
            .AsNoTracking()
            .Where(item => item.IsActive);

        if (normalizedCategory is not null)
        {
            query = query.Where(item => item.Category == normalizedCategory);
        }

        if (normalizedSpCode is not null)
        {
            query = query.Where(item => item.SpCode != null && item.SpCode.Contains(normalizedSpCode));
        }

        if (normalizedName is not null)
        {
            query = query.Where(item => item.Name.Contains(normalizedName));
        }

        if (normalizedSpecification is not null)
        {
            query = query.Where(item => item.Specification != null && item.Specification.Contains(normalizedSpecification));
        }

        query = prioritizeCritical
            ? query.OrderByDescending(item => item.IsCritical).ThenBy(item => item.SpCode).ThenBy(item => item.Name)
            : query.OrderBy(item => item.SpCode).ThenBy(item => item.Name);

        var items = query.ToList();
        PopulateLatestInventoryCheckValues(db, items);

        return items;
    }

    public IReadOnlyList<string> GetUnits()
    {
        using var db = _contextFactory();

        return db.Items
            .AsNoTracking()
            .Where(item => item.IsActive)
            .Select(item => item.Unit)
            .Where(unit => unit != null && unit.Trim() != string.Empty)
            .Select(unit => unit.Trim())
            .Distinct()
            .OrderBy(unit => unit)
            .ToList();
    }

    public IReadOnlyList<string> GetCategories()
    {
        using var db = _contextFactory();

        return db.Items
            .AsNoTracking()
            .Where(item => item.IsActive)
            .Select(item => item.Category)
            .Where(category => category != null && category.Trim() != string.Empty)
            .Select(category => category!.Trim())
            .Distinct()
            .OrderBy(category => category)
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
            throw new InvalidOperationException("\uC120\uD0DD\uD55C \uD488\uBAA9\uC744 \uCC3E\uC744 \uC218 \uC5C6\uC2B5\uB2C8\uB2E4.");
        }

        existing.SpCode = NormalizeSpCodeForStorage(changes.SpCode);
        existing.Name = changes.Name.Trim();
        existing.Specification = NormalizeOptional(changes.Specification);
        existing.Unit = NormalizeOptional(changes.Unit) ?? string.Empty;
        existing.TargetQuantity = changes.TargetQuantity;
        existing.Category = NormalizeOptional(changes.Category);
        existing.Note = NormalizeOptional(changes.Note);
        existing.IsCritical = changes.IsCritical;
        existing.UpdatedAt = GetNextTimestamp(existing.UpdatedAt);

        db.SaveChanges();
    }

    public void DeactivateItem(int itemId)
    {
        using var db = _contextFactory();
        var existing = db.Items.FirstOrDefault(item => item.Id == itemId && item.IsActive);
        if (existing is null)
        {
            throw new InvalidOperationException("\uC120\uD0DD\uD55C \uD488\uBAA9\uC744 \uCC3E\uC744 \uC218 \uC5C6\uC2B5\uB2C8\uB2E4.");
        }

        existing.IsActive = false;
        existing.UpdatedAt = GetNextTimestamp(existing.UpdatedAt);

        db.SaveChanges();
    }

    public static void Validate(Item item)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
        {
            throw new ArgumentException("\uBA85\uCE6D\uC744 \uC785\uB825\uD558\uC138\uC694.", nameof(item));
        }

        if (item.TargetQuantity < 0)
        {
            throw new ArgumentException("\uC801\uC815\uC218\uB7C9\uC740 0 \uC774\uC0C1\uC758 \uC815\uC218\uB9CC \uC785\uB825\uD560 \uC218 \uC788\uC2B5\uB2C8\uB2E4.", nameof(item));
        }
    }

    private static Item CopyEditableFields(Item item)
    {
        return new Item
        {
            PartCode = string.Empty,
            SpCode = NormalizeSpCodeForStorage(item.SpCode),
            Name = item.Name.Trim(),
            Specification = NormalizeOptional(item.Specification),
            Unit = NormalizeOptional(item.Unit) ?? string.Empty,
            TargetQuantity = item.TargetQuantity,
            Category = NormalizeOptional(item.Category),
            Note = NormalizeOptional(item.Note),
            IsCritical = item.IsCritical
        };
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public static string? NormalizeSpCodeForStorage(string? value)
    {
        var normalized = NormalizeOptional(value);
        if (normalized is null)
        {
            return null;
        }

        if (normalized.StartsWith("SP", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[2..];
        }

        if (normalized.Length == 0)
        {
            return null;
        }

        if (!normalized.All(char.IsDigit))
        {
            throw new ArgumentException("SP CODE는 숫자만 입력할 수 있습니다.", nameof(value));
        }

        return normalized;
    }

    private static string? NormalizeSpCodeForSearch(string? value)
    {
        var normalized = NormalizeOptional(value);
        if (normalized is null)
        {
            return null;
        }

        return normalized.StartsWith("SP", StringComparison.OrdinalIgnoreCase)
            ? normalized[2..]
            : normalized;
    }

    private static void PopulateLatestInventoryCheckValues(InventoryDbContext db, IReadOnlyList<Item> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        var itemIds = items.Select(item => item.Id).ToHashSet();
        var latestValuesByItemId = db.InventoryCheckItems
            .AsNoTracking()
            .Where(checkItem => itemIds.Contains(checkItem.ItemId))
            .Select(checkItem => new
            {
                checkItem.ItemId,
                checkItem.StockQuantity,
                checkItem.PurchaseQuantity,
                InventoryCheckItemId = checkItem.Id,
                InventoryCheckId = checkItem.InventoryCheckId,
                CheckDate = checkItem.InventoryCheck!.CheckDate
            })
            .AsEnumerable()
            .GroupBy(checkItem => checkItem.ItemId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .OrderByDescending(checkItem => checkItem.CheckDate)
                    .ThenByDescending(checkItem => checkItem.InventoryCheckId)
                    .ThenByDescending(checkItem => checkItem.InventoryCheckItemId)
                    .First());

        foreach (var item in items)
        {
            if (!latestValuesByItemId.TryGetValue(item.Id, out var latestValues))
            {
                continue;
            }

            item.LatestStockQuantity = latestValues.StockQuantity;
            item.LatestPurchaseQuantity = latestValues.PurchaseQuantity;
            item.LatestCheckDate = latestValues.CheckDate;
        }
    }

    private static DateTime GetNextTimestamp(DateTime previous)
    {
        var now = DateTime.UtcNow;
        return now > previous ? now : previous.AddTicks(1);
    }
}
