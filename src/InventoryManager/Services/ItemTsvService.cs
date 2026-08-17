using System.Text;
using InventoryManager.Data;
using InventoryManager.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Services;

public sealed class ItemTsvService
{
    public const int ColumnCount = 8;

    private readonly Func<InventoryDbContext> _contextFactory;

    public ItemTsvService()
        : this(() => new InventoryDbContext())
    {
    }

    public ItemTsvService(Func<InventoryDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public IReadOnlyList<ItemTsvPreviewRow> PreviewImport(string? tsv)
    {
        using var db = _contextFactory();
        return PreviewImport(db, tsv);
    }

    public ItemTsvImportResult Import(string? tsv, DateTime checkDate)
    {
        using var db = _contextFactory();
        using var transaction = db.Database.BeginTransaction();

        var previewRows = PreviewImport(db, tsv);
        var errorRows = previewRows.Where(row => row.Status == ItemTsvRowStatus.Error).ToList();
        if (errorRows.Count > 0)
        {
            throw new InvalidOperationException("TSV 오류 행이 있어 등록할 수 없습니다.");
        }

        var now = DateTime.UtcNow;
        var insertedCount = 0;
        var updatedCount = 0;
        var inventoryCheck = new InventoryCheck
        {
            CheckDate = checkDate.Date,
            Note = "TSV 가져오기",
            CreatedAt = now
        };

        foreach (var row in previewRows)
        {
            Item item;
            if (row.MatchedItemId.HasValue)
            {
                item = db.Items.Single(candidate => candidate.Id == row.MatchedItemId.Value && candidate.IsActive);
                item.SpCode = row.SpCode;
                item.Name = row.Name;
                item.Specification = row.Specification;
                item.Unit = row.Unit;
                item.TargetQuantity = row.TargetQuantity;
                item.Note = row.Note;
                item.UpdatedAt = GetNextTimestamp(item.UpdatedAt);
                updatedCount++;
            }
            else
            {
                item = new Item
                {
                    PartCode = string.Empty,
                    SpCode = row.SpCode,
                    Name = row.Name,
                    Specification = row.Specification,
                    Unit = row.Unit,
                    TargetQuantity = row.TargetQuantity,
                    Note = row.Note,
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.Items.Add(item);
                insertedCount++;
            }

            if (row.StockQuantity.HasValue)
            {
                inventoryCheck.Items.Add(new InventoryCheckItem
                {
                    Item = item,
                    SpCodeSnapshot = row.SpCode,
                    NameSnapshot = row.Name,
                    SpecificationSnapshot = row.Specification,
                    UnitSnapshot = row.Unit,
                    CategorySnapshot = item.Category,
                    TargetQuantitySnapshot = row.TargetQuantity,
                    StockQuantity = row.StockQuantity.Value,
                    PurchaseQuantity = row.PurchaseQuantity ?? 0
                });
            }
        }

        if (inventoryCheck.Items.Count > 0)
        {
            db.InventoryChecks.Add(inventoryCheck);
        }

        db.SaveChanges();
        transaction.Commit();

        return new ItemTsvImportResult(insertedCount, updatedCount, inventoryCheck.Items.Count, previewRows.Count);
    }

    public string Export(bool includeHeader = false)
    {
        using var db = _contextFactory();
        var items = db.Items
            .AsNoTracking()
            .Where(item => item.IsActive)
            .OrderBy(item => item.SpCode == null)
            .ThenBy(item => item.SpCode)
            .ThenBy(item => item.Name)
            .ToList();

        var latestByItemId = GetLatestInventoryValuesByItemId(db, items.Select(item => item.Id).ToHashSet());
        var builder = new StringBuilder();

        if (includeHeader)
        {
            AppendTsvRow(builder, ["SP CODE", "명칭", "규격", "단위", "요청수량", "적정수량", "재고수량", "비고"]);
        }

        foreach (var item in items)
        {
            latestByItemId.TryGetValue(item.Id, out var latest);
            AppendTsvRow(builder,
            [
                ItemDisplay.FormatSpCode(item.SpCode),
                item.Name,
                item.Specification ?? string.Empty,
                item.Unit,
                latest?.PurchaseQuantity.ToString() ?? string.Empty,
                item.TargetQuantity.ToString(),
                latest?.StockQuantity.ToString() ?? string.Empty,
                item.Note ?? string.Empty
            ]);
        }

        return builder.ToString();
    }

    private static IReadOnlyList<ItemTsvPreviewRow> PreviewImport(InventoryDbContext db, string? tsv)
    {
        var rows = new List<ItemTsvPreviewRow>();
        if (string.IsNullOrWhiteSpace(tsv))
        {
            return rows;
        }

        var lineNumber = 0;
        foreach (var rawLine in tsv.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(rawLine) || rawLine.Split('\t').All(field => string.IsNullOrWhiteSpace(field)))
            {
                continue;
            }

            var fields = rawLine.Split('\t').Select(field => field.Trim()).ToArray();
            if (fields.Length != ColumnCount)
            {
                rows.Add(ItemTsvPreviewRow.Error(lineNumber, "8개 열이 필요합니다."));
                continue;
            }

            rows.Add(ParseRow(db, lineNumber, fields));
        }

        return rows;
    }

    private static ItemTsvPreviewRow ParseRow(InventoryDbContext db, int lineNumber, string[] fields)
    {
        var errors = new List<string>();
        var spCode = TryNormalizeSpCode(fields[0], errors);
        var name = NormalizeOptional(fields[1]);
        var specification = NormalizeOptional(fields[2]);
        var unit = NormalizeOptional(fields[3]) ?? string.Empty;
        var purchaseQuantity = TryParseOptionalQuantity(fields[4], "요청수량", errors, blankAsZero: false);
        var targetQuantity = TryParseRequiredQuantity(fields[5], "적정수량", errors);
        var stockQuantity = TryParseOptionalQuantity(fields[6], "재고수량", errors, blankAsZero: false);
        var note = NormalizeOptional(fields[7]);

        if (name is null)
        {
            errors.Add("명칭은 필수입니다.");
            name = string.Empty;
        }

        if (errors.Count > 0)
        {
            return ItemTsvPreviewRow.Error(lineNumber, string.Join(" ", errors), spCode, name, specification, unit, purchaseQuantity, targetQuantity, stockQuantity, note);
        }

        var match = FindMatch(db, spCode, name, specification, unit);
        if (match.ErrorMessage is not null)
        {
            return ItemTsvPreviewRow.Error(lineNumber, match.ErrorMessage, spCode, name, specification, unit, purchaseQuantity, targetQuantity, stockQuantity, note);
        }

        return new ItemTsvPreviewRow(
            lineNumber,
            spCode,
            name,
            specification,
            unit,
            purchaseQuantity,
            targetQuantity,
            stockQuantity,
            note,
            match.ItemId.HasValue ? ItemTsvRowStatus.Update : ItemTsvRowStatus.New,
            match.ItemId,
            string.Empty);
    }

    private static ItemTsvMatchResult FindMatch(InventoryDbContext db, string? spCode, string name, string? specification, string unit)
    {
        if (spCode is not null)
        {
            var matches = db.Items.AsNoTracking().Where(item => item.SpCode == spCode).ToList();
            if (matches.Count > 1)
            {
                return new ItemTsvMatchResult(null, "SP CODE가 여러 품목과 일치합니다.");
            }

            var match = matches.SingleOrDefault();
            if (match is null)
            {
                return new ItemTsvMatchResult(null, null);
            }

            return match.IsActive
                ? new ItemTsvMatchResult(match.Id, null)
                : new ItemTsvMatchResult(null, "비활성 품목의 SP CODE와 충돌합니다.");
        }

        var exactMatches = db.Items
            .AsNoTracking()
            .Where(item => item.Name == name && item.Specification == specification && item.Unit == unit)
            .ToList();

        var activeMatches = exactMatches.Where(item => item.IsActive).ToList();
        if (activeMatches.Count == 1)
        {
            return new ItemTsvMatchResult(activeMatches[0].Id, null);
        }

        if (activeMatches.Count > 1)
        {
            return new ItemTsvMatchResult(null, "명칭/규격/단위가 여러 품목과 일치합니다.");
        }

        if (exactMatches.Any(item => !item.IsActive))
        {
            return new ItemTsvMatchResult(null, "비활성 품목의 명칭/규격/단위와 충돌합니다.");
        }

        return new ItemTsvMatchResult(null, null);
    }

    private static string? TryNormalizeSpCode(string value, ICollection<string> errors)
    {
        try
        {
            return ItemService.NormalizeSpCodeForStorage(value);
        }
        catch (ArgumentException)
        {
            errors.Add("SP CODE는 SP 접두어 뒤 숫자만 허용합니다.");
            return null;
        }
    }

    private static int TryParseRequiredQuantity(string value, string columnName, ICollection<string> errors)
    {
        if (!int.TryParse(value, out var quantity) || quantity < 0)
        {
            errors.Add($"{columnName}은 0 이상의 정수여야 합니다.");
            return 0;
        }

        return quantity;
    }

    private static int? TryParseOptionalQuantity(string value, string columnName, ICollection<string> errors, bool blankAsZero)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return blankAsZero ? 0 : null;
        }

        if (int.TryParse(value, out var quantity) && quantity >= 0)
        {
            return quantity;
        }

        errors.Add($"{columnName}은 빈 값 또는 0 이상의 정수여야 합니다.");
        return null;
    }

    private static IReadOnlyDictionary<int, LatestInventoryValues> GetLatestInventoryValuesByItemId(InventoryDbContext db, IReadOnlySet<int> itemIds)
    {
        if (itemIds.Count == 0)
        {
            return new Dictionary<int, LatestInventoryValues>();
        }

        return db.InventoryCheckItems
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
                group =>
                {
                    var latest = group
                        .OrderByDescending(checkItem => checkItem.CheckDate)
                        .ThenByDescending(checkItem => checkItem.InventoryCheckId)
                        .ThenByDescending(checkItem => checkItem.InventoryCheckItemId)
                        .First();
                    return new LatestInventoryValues(latest.StockQuantity, latest.PurchaseQuantity);
                });
    }

    private static void AppendTsvRow(StringBuilder builder, IReadOnlyList<string> fields)
    {
        if (builder.Length > 0)
        {
            builder.Append('\n');
        }

        builder.Append(string.Join('\t', fields));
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

    private sealed record ItemTsvMatchResult(int? ItemId, string? ErrorMessage);
    private sealed record LatestInventoryValues(int StockQuantity, int PurchaseQuantity);
}

public sealed record ItemTsvPreviewRow(
    int LineNumber,
    string? SpCode,
    string Name,
    string? Specification,
    string Unit,
    int? PurchaseQuantity,
    int TargetQuantity,
    int? StockQuantity,
    string? Note,
    ItemTsvRowStatus Status,
    int? MatchedItemId,
    string ErrorMessage)
{
    public string DisplaySpCode => ItemDisplay.FormatSpCode(SpCode);
    public string DisplayPurchaseQuantity => PurchaseQuantity?.ToString() ?? string.Empty;
    public string DisplayStockQuantity => StockQuantity?.ToString() ?? string.Empty;
    public string StatusText => Status switch
    {
        ItemTsvRowStatus.New => "신규",
        ItemTsvRowStatus.Update => "업데이트",
        _ => "오류"
    };

    public static ItemTsvPreviewRow Error(
        int lineNumber,
        string errorMessage,
        string? spCode = null,
        string name = "",
        string? specification = null,
        string unit = "",
        int? purchaseQuantity = null,
        int targetQuantity = 0,
        int? stockQuantity = null,
        string? note = null)
    {
        return new ItemTsvPreviewRow(lineNumber, spCode, name, specification, unit, purchaseQuantity, targetQuantity, stockQuantity, note, ItemTsvRowStatus.Error, null, errorMessage);
    }
}

public enum ItemTsvRowStatus
{
    New,
    Update,
    Error
}

public sealed record ItemTsvImportResult(int InsertedCount, int UpdatedCount, int InventoryItemCount, int TotalRows);
