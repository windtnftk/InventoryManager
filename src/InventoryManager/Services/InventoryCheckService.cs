using InventoryManager.Data;
using InventoryManager.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Services;

public sealed class InventoryCheckService
{
    private readonly Func<InventoryDbContext> _contextFactory;

    public InventoryCheckService()
        : this(() => new InventoryDbContext())
    {
    }

    public InventoryCheckService(Func<InventoryDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public IReadOnlyList<InventoryCheckEntry> GetActiveItemsForCheck(bool prioritizeCritical = false)
    {
        using var db = _contextFactory();

        var query = db.Items
            .AsNoTracking()
            .Where(item => item.IsActive);

        query = prioritizeCritical
            ? query.OrderByDescending(item => item.IsCritical).ThenBy(item => item.SpCode).ThenBy(item => item.Name)
            : query.OrderBy(item => item.SpCode).ThenBy(item => item.Name);

        var items = query.ToList();
        var previousStockByItemId = GetPreviousStockByItemId(db, items.Select(item => item.Id).ToHashSet());

        return items
            .Select(item =>
            {
                var previousStock = previousStockByItemId.TryGetValue(item.Id, out var stockQuantity)
                    ? stockQuantity
                    : (int?)null;

                return new InventoryCheckEntry(
                    item.Id,
                    item.SpCode,
                    item.Name,
                    item.Specification,
                    item.Unit,
                    item.Category,
                    item.TargetQuantity,
                    null,
                    null,
                    item.IsCritical,
                    previousStock);
            })
            .ToList();
    }

    public IReadOnlyList<string> GetCategoriesForCheck()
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

    public static IReadOnlyList<InventoryCheckEntry> SearchInventoryCheckEntries(
        IEnumerable<InventoryCheckEntry> entries,
        string? spCode,
        string? name,
        string? specification,
        string? category,
        bool prioritizeCritical = true)
    {
        var normalizedSpCode = NormalizeSpCodeForSearch(spCode);
        var normalizedName = NormalizeOptional(name);
        var normalizedSpecification = NormalizeOptional(specification);
        var normalizedCategory = NormalizeOptional(category);

        var query = entries.AsEnumerable();

        if (normalizedCategory is not null)
        {
            query = query.Where(entry => entry.CategorySnapshot == normalizedCategory);
        }

        if (normalizedSpCode is not null)
        {
            query = query.Where(entry => entry.SpCodeSnapshot is not null && entry.SpCodeSnapshot.Contains(normalizedSpCode, StringComparison.OrdinalIgnoreCase));
        }

        if (normalizedName is not null)
        {
            query = query.Where(entry => entry.NameSnapshot.Contains(normalizedName, StringComparison.OrdinalIgnoreCase));
        }

        if (normalizedSpecification is not null)
        {
            query = query.Where(entry => entry.SpecificationSnapshot is not null && entry.SpecificationSnapshot.Contains(normalizedSpecification, StringComparison.OrdinalIgnoreCase));
        }

        query = prioritizeCritical
            ? query.OrderByDescending(entry => entry.IsCritical).ThenBy(entry => entry.SpCodeSnapshot).ThenBy(entry => entry.NameSnapshot)
            : query.OrderBy(entry => entry.SpCodeSnapshot).ThenBy(entry => entry.NameSnapshot);

        return query.ToList();
    }

    public InventoryCheck CreateInventoryCheck(DateTime checkDate, string? note, IEnumerable<InventoryCheckEntry> entries)
    {
        var entryList = entries.ToList();
        if (entryList.Count == 0)
        {
            throw new ArgumentException("저장할 재고조사 품목이 없습니다.", nameof(entries));
        }

        ValidateEntries(entryList);

        using var db = _contextFactory();
        using var transaction = db.Database.BeginTransaction();

        var itemIds = entryList.Select(entry => entry.ItemId).ToHashSet();
        var activeItems = db.Items
            .Where(item => item.IsActive && itemIds.Contains(item.Id))
            .ToDictionary(item => item.Id);

        if (activeItems.Count != itemIds.Count)
        {
            throw new InvalidOperationException("재고조사 대상 품목 중 현재 활성 상태가 아닌 품목이 있습니다.");
        }

        var inventoryCheck = new InventoryCheck
        {
            CheckDate = checkDate.Date,
            Note = NormalizeOptional(note),
            CreatedAt = DateTime.UtcNow
        };

        foreach (var entry in entryList)
        {
            var item = activeItems[entry.ItemId];
            var stockQuantity = entry.StockQuantity!.Value;
            var purchaseQuantity = entry.PurchaseQuantity ?? 0;

            inventoryCheck.Items.Add(new InventoryCheckItem
            {
                ItemId = item.Id,
                SpCodeSnapshot = item.SpCode,
                NameSnapshot = item.Name,
                SpecificationSnapshot = item.Specification,
                UnitSnapshot = item.Unit,
                CategorySnapshot = item.Category,
                TargetQuantitySnapshot = item.TargetQuantity,
                StockQuantity = stockQuantity,
                PurchaseQuantity = purchaseQuantity
            });
        }

        db.InventoryChecks.Add(inventoryCheck);
        db.SaveChanges();
        transaction.Commit();

        return inventoryCheck;
    }

    public IReadOnlyList<InventoryCheckSummary> GetInventoryChecks(DateTime? checkDate = null)
    {
        using var db = _contextFactory();

        var query = db.InventoryChecks
            .AsNoTracking()
            .Include(check => check.Items)
            .AsQueryable();

        if (checkDate.HasValue)
        {
            var date = checkDate.Value.Date;
            query = query.Where(check => check.CheckDate == date);
        }

        return query
            .OrderByDescending(check => check.CheckDate)
            .ThenByDescending(check => check.Id)
            .Select(check => new InventoryCheckSummary(
                check.Id,
                check.CheckDate,
                check.Items.Count,
                check.Items.Count(item => item.PurchaseQuantity > 0),
                check.Note))
            .ToList();
    }

    public InventoryCheckDetail GetInventoryCheckDetail(int inventoryCheckId)
    {
        using var db = _contextFactory();

        var check = db.InventoryChecks
            .AsNoTracking()
            .Include(inventoryCheck => inventoryCheck.Items)
            .SingleOrDefault(inventoryCheck => inventoryCheck.Id == inventoryCheckId);

        if (check is null)
        {
            throw new InvalidOperationException("선택한 재고조사 이력을 찾을 수 없습니다.");
        }

        var items = check.Items
            .OrderBy(item => item.SpCodeSnapshot)
            .ThenBy(item => item.NameSnapshot)
            .Select(item => new InventoryCheckDetailItem(
                item.ItemId,
                item.SpCodeSnapshot,
                item.NameSnapshot,
                item.SpecificationSnapshot,
                item.UnitSnapshot,
                item.CategorySnapshot,
                item.TargetQuantitySnapshot,
                item.StockQuantity,
                item.PurchaseQuantity))
            .ToList();

        return new InventoryCheckDetail(check.Id, check.CheckDate, check.Note, items);
    }

    public static int CalculateRecommendedPurchase(int targetQuantity, int stockQuantity)
    {
        if (targetQuantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetQuantity));
        }

        if (stockQuantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stockQuantity));
        }

        return Math.Max(targetQuantity - stockQuantity, 0);
    }

    private static void ValidateEntries(IEnumerable<InventoryCheckEntry> entries)
    {
        foreach (var entry in entries)
        {
            if (entry.TargetQuantitySnapshot < 0)
            {
                throw new ArgumentException("적정수량은 0 이상의 정수여야 합니다.", nameof(entries));
            }

            if (!entry.StockQuantity.HasValue)
            {
                throw new ArgumentException("모든 품목의 재고수량을 입력하세요.", nameof(entries));
            }

            if (entry.StockQuantity.Value < 0)
            {
                throw new ArgumentException("재고수량은 0 이상의 정수여야 합니다.", nameof(entries));
            }

            if (entry.PurchaseQuantity.HasValue && entry.PurchaseQuantity.Value < 0)
            {
                throw new ArgumentException("구매수량은 0 이상의 정수여야 합니다.", nameof(entries));
            }
        }
    }

    private static IReadOnlyDictionary<int, int> GetPreviousStockByItemId(InventoryDbContext db, IReadOnlySet<int> itemIds)
    {
        if (itemIds.Count == 0)
        {
            return new Dictionary<int, int>();
        }

        return db.InventoryCheckItems
            .AsNoTracking()
            .Where(checkItem => itemIds.Contains(checkItem.ItemId))
            .Select(checkItem => new
            {
                checkItem.ItemId,
                checkItem.StockQuantity,
                InventoryCheckItemId = checkItem.Id,
                checkItem.InventoryCheckId,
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
                    .First()
                    .StockQuantity);
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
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
}

public sealed record InventoryCheckEntry(
    int ItemId,
    string? SpCodeSnapshot,
    string NameSnapshot,
    string? SpecificationSnapshot,
    string UnitSnapshot,
    string? CategorySnapshot,
    int TargetQuantitySnapshot,
    int? StockQuantity,
    int? PurchaseQuantity,
    bool IsCritical = false,
    int? PreviousStockQuantity = null)
{
    public string DisplaySpCode => ItemDisplay.FormatSpCode(SpCodeSnapshot);

    public int? RecommendedPurchaseQuantity => StockQuantity.HasValue
        ? InventoryCheckService.CalculateRecommendedPurchase(TargetQuantitySnapshot, StockQuantity.Value)
        : null;
}

public sealed record InventoryCheckSummary(
    int Id,
    DateTime CheckDate,
    int ItemCount,
    int PurchaseItemCount,
    string? Note);

public sealed record InventoryCheckDetail(
    int Id,
    DateTime CheckDate,
    string? Note,
    IReadOnlyList<InventoryCheckDetailItem> Items);

public sealed record InventoryCheckDetailItem(
    int ItemId,
    string? SpCodeSnapshot,
    string NameSnapshot,
    string? SpecificationSnapshot,
    string UnitSnapshot,
    string? CategorySnapshot,
    int TargetQuantitySnapshot,
    int StockQuantity,
    int PurchaseQuantity)
{
    public string DisplaySpCode => ItemDisplay.FormatSpCode(SpCodeSnapshot);
}
