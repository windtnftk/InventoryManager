using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using InventoryManager.Views;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Tests;

public sealed class InventoryCheckServiceTests
{
    [Fact]
    public void GetActiveItemsForCheck_returns_only_active_items()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        itemService.AddItem(new Item { SpCode = "000001", Name = "Active", Unit = "EA", TargetQuantity = 10 });
        var inactive = itemService.AddItem(new Item { SpCode = "000002", Name = "Inactive", Unit = "EA", TargetQuantity = 10 });
        itemService.DeactivateItem(inactive.Id);

        var entries = checkService.GetActiveItemsForCheck();

        var entry = Assert.Single(entries);
        Assert.Equal("Active", entry.NameSnapshot);
    }

    [Fact]
    public void GetActiveItemsForCheck_can_prioritize_critical_items()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        itemService.AddItem(new Item { SpCode = "000001", Name = "Normal", TargetQuantity = 1 });
        itemService.AddItem(new Item { SpCode = "000002", Name = "Critical", TargetQuantity = 1, IsCritical = true });

        var entries = checkService.GetActiveItemsForCheck(prioritizeCritical: true);

        Assert.Equal(["Critical", "Normal"], entries.Select(entry => entry.NameSnapshot));
    }

    [Fact]
    public void GetActiveItemsForCheck_loads_latest_previous_stock_and_leaves_inputs_blank()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Repeated", TargetQuantity = 10 });

        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 16),
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 1, 0)]);
        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 17),
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 4, 0)]);

        var entry = Assert.Single(checkService.GetActiveItemsForCheck());

        Assert.Equal(4, entry.PreviousStockQuantity);
        Assert.Null(entry.StockQuantity);
        Assert.Null(entry.PurchaseQuantity);
        Assert.Null(entry.RecommendedPurchaseQuantity);
    }

    [Fact]
    public void GetActiveItemsForCheck_leaves_previous_and_confirmed_stock_blank_without_history()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        itemService.AddItem(new Item { Name = "New", TargetQuantity = 10 });

        var entry = Assert.Single(checkService.GetActiveItemsForCheck());

        Assert.Null(entry.PreviousStockQuantity);
        Assert.Null(entry.StockQuantity);
        Assert.Null(entry.RecommendedPurchaseQuantity);
    }

    [Fact]
    public void GetCategoriesForCheck_returns_active_item_categories()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        itemService.AddItem(new Item { Name = "Bearing", TargetQuantity = 1, Category = "Hardware" });
        itemService.AddItem(new Item { Name = "Cable", TargetQuantity = 1, Category = "Cable" });
        itemService.AddItem(new Item { Name = "Duplicate", TargetQuantity = 1, Category = "Hardware" });
        var inactive = itemService.AddItem(new Item { Name = "Inactive", TargetQuantity = 1, Category = "Archive" });
        itemService.DeactivateItem(inactive.Id);

        var categories = checkService.GetCategoriesForCheck();

        Assert.Equal(["Cable", "Hardware"], categories);
    }

    [Fact]
    public void SearchInventoryCheckEntries_applies_all_search_conditions_with_and_logic()
    {
        var entries = new[]
        {
            new InventoryCheckEntry(1, "000123", "Bearing", "M8", "EA", "Hardware", 10, 1, 9, true),
            new InventoryCheckEntry(2, "000124", "Bearing", "M10", "EA", "Hardware", 10, 1, 9),
            new InventoryCheckEntry(3, "000123", "Cable", "M8", "M", "Cable", 10, 1, 9)
        };

        var results = InventoryCheckService.SearchInventoryCheckEntries(
            entries,
            "SP000123",
            "Bearing",
            "M8",
            "Hardware");

        var result = Assert.Single(results);
        Assert.Equal(1, result.ItemId);
    }

    [Fact]
    public void SearchInventoryCheckEntries_prioritizes_critical_items_without_filtering_normal_items()
    {
        var entries = new[]
        {
            new InventoryCheckEntry(1, "000001", "Normal", null, "EA", null, 1, 0, 1),
            new InventoryCheckEntry(2, "000002", "Critical", null, "EA", null, 1, 0, 1, true)
        };

        var prioritized = InventoryCheckService.SearchInventoryCheckEntries(entries, null, null, null, null, prioritizeCritical: true);
        var normalSort = InventoryCheckService.SearchInventoryCheckEntries(entries, null, null, null, null, prioritizeCritical: false);

        Assert.Equal([2, 1], prioritized.Select(entry => entry.ItemId));
        Assert.Equal([1, 2], normalSort.Select(entry => entry.ItemId));
    }

    [Fact]
    public void CreateInventoryCheck_saves_check_date_note_created_at_and_items()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item
        {
            SpCode = "001234",
            Name = "Cable",
            Specification = "3WAY",
            Unit = "M",
            TargetQuantity = 10,
            Category = "CABLE"
        });

        var check = checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 17, 15, 30, 0),
            " Monthly check ",
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 3, 7)]);

        using var verify = database.CreateContext();
        var saved = verify.InventoryChecks.Include(inventoryCheck => inventoryCheck.Items).Single();

        Assert.Equal(check.Id, saved.Id);
        Assert.Equal(new DateTime(2026, 8, 17), saved.CheckDate);
        Assert.Equal("Monthly check", saved.Note);
        Assert.NotEqual(default, saved.CreatedAt);
        var savedItem = Assert.Single(saved.Items);
        Assert.Equal(item.Id, savedItem.ItemId);
        Assert.Equal("001234", savedItem.SpCodeSnapshot);
        Assert.Equal("Cable", savedItem.NameSnapshot);
        Assert.Equal("3WAY", savedItem.SpecificationSnapshot);
        Assert.Equal("M", savedItem.UnitSnapshot);
        Assert.Equal("CABLE", savedItem.CategorySnapshot);
        Assert.Equal(10, savedItem.TargetQuantitySnapshot);
        Assert.Equal(3, savedItem.StockQuantity);
        Assert.Equal(7, savedItem.PurchaseQuantity);
    }

    [Fact]
    public void CreateInventoryCheck_allows_zero_quantities()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Zero", TargetQuantity = 0 });

        checkService.CreateInventoryCheck(
            DateTime.Today,
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 0, 0)]);

        using var verify = database.CreateContext();
        var savedItem = verify.InventoryCheckItems.Single();
        Assert.Equal(0, savedItem.StockQuantity);
        Assert.Equal(0, savedItem.PurchaseQuantity);
    }

    [Fact]
    public void CreateInventoryCheck_rejects_missing_stock_quantity()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Missing Stock", TargetQuantity = 1 });

        Assert.Throws<ArgumentException>(() => checkService.CreateInventoryCheck(
            DateTime.Today,
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, null, 0)]));
    }

    [Fact]
    public void CreateInventoryCheck_rejects_negative_quantities()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Negative", TargetQuantity = 1 });

        Assert.Throws<ArgumentException>(() => checkService.CreateInventoryCheck(
            DateTime.Today,
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, -1, 0)]));

        Assert.Throws<ArgumentException>(() => checkService.CreateInventoryCheck(
            DateTime.Today,
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 0, -1)]));
    }

    [Fact]
    public void Snapshot_values_remain_after_item_name_and_target_quantity_change()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { SpCode = "000001", Name = "Original", Unit = "EA", TargetQuantity = 10 });

        checkService.CreateInventoryCheck(
            DateTime.Today,
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 3, 7)]);

        itemService.UpdateItem(item.Id, new Item { SpCode = "000001", Name = "Changed", Unit = "EA", TargetQuantity = 20 });

        var detail = checkService.GetInventoryCheckDetail(checkService.GetInventoryChecks().Single().Id);
        var detailItem = Assert.Single(detail.Items);
        Assert.Equal("Original", detailItem.NameSnapshot);
        Assert.Equal(10, detailItem.TargetQuantitySnapshot);
    }

    [Theory]
    [InlineData(10, 3, 7)]
    [InlineData(10, 10, 0)]
    [InlineData(10, 15, 0)]
    public void CalculateRecommendedPurchase_uses_target_minus_stock_floor_at_zero(int target, int stock, int expected)
    {
        Assert.Equal(expected, InventoryCheckService.CalculateRecommendedPurchase(target, stock));
    }

    [Fact]
    public void CreateInventoryCheck_saves_zero_when_purchase_quantity_is_blank()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Recommended", TargetQuantity = 10 });

        checkService.CreateInventoryCheck(
            DateTime.Today,
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 3, null)]);

        using var verify = database.CreateContext();
        Assert.Equal(0, verify.InventoryCheckItems.Single().PurchaseQuantity);
    }

    [Fact]
    public void InventoryCheckRowViewModel_starts_confirmed_stock_and_purchase_blank()
    {
        var entry = new InventoryCheckEntry(1, "000001", "Blank", null, "EA", null, 10, null, null, false, 4);

        var row = new InventoryCheckRowViewModel(entry);

        Assert.Equal("4", row.DisplayPreviousStockQuantity);
        Assert.Equal(string.Empty, row.StockQuantityText);
        Assert.Equal(string.Empty, row.PurchaseQuantityText);
        Assert.Equal(string.Empty, row.RecommendedPurchaseText);
        Assert.False(row.IsConfirmed);
    }

    [Fact]
    public void InventoryCheckRowViewModel_stock_input_controls_confirmation_and_recommendation()
    {
        var entry = new InventoryCheckEntry(1, "000001", "Input", null, "EA", null, 10, null, null, false, 4);
        var row = new InventoryCheckRowViewModel(entry);

        row.StockQuantityText = "3";

        Assert.True(row.IsConfirmed);
        Assert.Equal("7", row.RecommendedPurchaseText);
        Assert.True(row.HasComparableStockChange);

        row.StockQuantityText = string.Empty;

        Assert.False(row.IsConfirmed);
        Assert.Equal(string.Empty, row.RecommendedPurchaseText);
        Assert.False(row.HasComparableStockChange);
    }

    [Fact]
    public void InventoryCheckRowViewModel_purchase_input_does_not_confirm_item()
    {
        var entry = new InventoryCheckEntry(1, "000001", "Purchase", null, "EA", null, 10, null, null, false, null);
        var row = new InventoryCheckRowViewModel(entry);

        row.PurchaseQuantityText = "0";

        Assert.False(row.IsConfirmed);
        Assert.Equal("0", row.PurchaseQuantityText);
        Assert.True(row.HasUnsavedInput);
    }

    [Fact]
    public void InventoryCheckReviewItem_calculates_delta_and_purchase_values()
    {
        var entry = new InventoryCheckEntry(1, "000001", "Review", "M8", "EA", "Hardware", 10, 7, null, false, 4);

        var review = InventoryCheckReviewItem.FromEntry(entry);

        Assert.Equal("+3", review.DeltaText);
        Assert.Equal("변경", review.ChangeStatus);
        Assert.Equal("3", review.RecommendedPurchaseText);
        Assert.Equal(0, review.PurchaseQuantity);
    }

    [Fact]
    public void InventoryCheck_can_be_reloaded_from_sqlite_file()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Persistent", Unit = "EA", TargetQuantity = 5 });

        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 17),
            "Saved",
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 2, 3)]);

        var reloadedService = database.CreateInventoryCheckService();
        var summary = Assert.Single(reloadedService.GetInventoryChecks());
        var detail = reloadedService.GetInventoryCheckDetail(summary.Id);

        Assert.Equal(new DateTime(2026, 8, 17), summary.CheckDate);
        Assert.Equal(1, summary.ItemCount);
        Assert.Equal(1, summary.PurchaseItemCount);
        Assert.Equal("Saved", detail.Note);
        Assert.Equal(3, detail.Items.Single().PurchaseQuantity);
    }

    [Fact]
    public void DatabaseInitializer_adds_inventory_check_tables_to_existing_items_database_without_deleting_items()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), "InventoryManagerTests", $"{Guid.NewGuid():N}.db");
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

        try
        {
            using (var connection = new SqliteConnection($"Data Source={databasePath}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    CREATE TABLE Items (
                        Id INTEGER NOT NULL CONSTRAINT PK_Items PRIMARY KEY AUTOINCREMENT,
                        PartCode TEXT NOT NULL,
                        SpCode TEXT NULL,
                        Name TEXT NOT NULL,
                        Specification TEXT NULL,
                        Unit TEXT NOT NULL,
                        TargetQuantity INTEGER NOT NULL,
                        Category TEXT NULL,
                        Note TEXT NULL,
                        IsActive INTEGER NOT NULL DEFAULT 1,
                        CreatedAt TEXT NOT NULL,
                        UpdatedAt TEXT NOT NULL
                    );

                    INSERT INTO Items (
                        PartCode,
                        SpCode,
                        Name,
                        Specification,
                        Unit,
                        TargetQuantity,
                        Category,
                        Note,
                        IsActive,
                        CreatedAt,
                        UpdatedAt
                    )
                    VALUES (
                        '',
                        '000001',
                        'Existing Item',
                        NULL,
                        'EA',
                        4,
                        'Existing',
                        NULL,
                        1,
                        '2026-08-17T00:00:00Z',
                        '2026-08-17T00:00:00Z'
                    );
                    """;
                command.ExecuteNonQuery();
            }

            DatabaseInitializer.EnsureDatabaseCreated(databasePath);

            using var verify = CreateContext(databasePath);
            var existingItem = verify.Items.Single();
            Assert.Equal("Existing Item", existingItem.Name);
            Assert.False(existingItem.IsCritical);
            Assert.True(TableExists(verify, "InventoryChecks"));
            Assert.True(TableExists(verify, "InventoryCheckItems"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();

            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    private static InventoryDbContext CreateContext(string databasePath)
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlite($"Data Source={databasePath}")
            .Options;

        return new InventoryDbContext(options);
    }

    private static bool TableExists(InventoryDbContext db, string tableName)
    {
        var connection = db.Database.GetDbConnection();
        connection.Open();

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $tableName;";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "$tableName";
            parameter.Value = tableName;
            command.Parameters.Add(parameter);

            return Convert.ToInt32(command.ExecuteScalar()) == 1;
        }
        finally
        {
            connection.Close();
        }
    }

    private sealed class TestDatabase : IDisposable
    {
        private readonly string _databasePath;

        private TestDatabase(string databasePath)
        {
            _databasePath = databasePath;
        }

        public static TestDatabase Create()
        {
            var databasePath = Path.Combine(Path.GetTempPath(), "InventoryManagerTests", $"{Guid.NewGuid():N}.db");
            Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

            var database = new TestDatabase(databasePath);
            using var setup = database.CreateContext();
            setup.Database.EnsureDeleted();
            setup.Database.EnsureCreated();

            return database;
        }

        public ItemService CreateItemService()
        {
            return new ItemService(CreateContext);
        }

        public InventoryCheckService CreateInventoryCheckService()
        {
            return new InventoryCheckService(CreateContext);
        }

        public InventoryDbContext CreateContext()
        {
            return InventoryCheckServiceTests.CreateContext(_databasePath);
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();

            if (File.Exists(_databasePath))
            {
                File.Delete(_databasePath);
            }
        }
    }
}
