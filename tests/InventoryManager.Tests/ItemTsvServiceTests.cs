using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Tests;

public sealed class ItemTsvServiceTests
{
    [Theory]
    [InlineData("SP123123", "123123")]
    [InlineData("sp123123", "123123")]
    [InlineData("123123", "123123")]
    [InlineData("SP000123", "000123")]
    [InlineData("", null)]
    public void PreviewImport_normalizes_sp_code_for_import(string input, string? expected)
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        var row = Assert.Single(service.PreviewImport($"{input}\tName\tSpec\tEA\t1\t2\t3\tNote"));

        Assert.Equal(expected, row.SpCode);
        Assert.NotEqual(ItemTsvRowStatus.Error, row.Status);
    }

    [Theory]
    [InlineData("SP12A")]
    [InlineData("SPABC")]
    [InlineData("ABC")]
    public void PreviewImport_marks_invalid_sp_code_as_error(string input)
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        var row = Assert.Single(service.PreviewImport($"{input}\tName\tSpec\tEA\t1\t2\t3\tNote"));

        Assert.Equal(ItemTsvRowStatus.Error, row.Status);
        Assert.Contains("SP CODE", row.ErrorMessage);
    }

    [Fact]
    public void PreviewImport_requires_exactly_eight_columns()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        var row = Assert.Single(service.PreviewImport("SP1\tName\tSpec"));

        Assert.Equal(ItemTsvRowStatus.Error, row.Status);
        Assert.Contains("8", row.ErrorMessage);
    }

    [Fact]
    public void PreviewImport_validates_required_name_and_integer_columns()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        var rows = service.PreviewImport("SP1\t \tSpec\tEA\t-1\tbad\t2.5\tNote");

        var row = Assert.Single(rows);
        Assert.Equal(ItemTsvRowStatus.Error, row.Status);
        Assert.Contains("명칭", row.ErrorMessage);
        Assert.Contains("요청수량", row.ErrorMessage);
        Assert.Contains("적정수량", row.ErrorMessage);
        Assert.Contains("재고수량", row.ErrorMessage);
    }

    [Fact]
    public void PreviewImport_skips_blank_lines_and_trims_fields()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        var rows = service.PreviewImport("\r\n  \t  \t  \r\n SP0001 \t Name \t Spec \t EA \t \t 5 \t \t Note \r\n");

        var row = Assert.Single(rows);
        Assert.Equal(3, row.LineNumber);
        Assert.Equal("0001", row.SpCode);
        Assert.Equal("Name", row.Name);
        Assert.Null(row.PurchaseQuantity);
        Assert.Null(row.StockQuantity);
    }

    [Fact]
    public void PreviewImport_matches_existing_item_by_sp_code_before_name_fields()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var existing = itemService.AddItem(new Item { SpCode = "000123", Name = "Old", Specification = "Old", Unit = "EA", TargetQuantity = 1 });
        var service = database.CreateTsvService();

        var row = Assert.Single(service.PreviewImport("SP000123\tNew\tSpec\tBOX\t1\t2\t3\tNote"));

        Assert.Equal(ItemTsvRowStatus.Update, row.Status);
        Assert.Equal(existing.Id, row.MatchedItemId);
    }

    [Fact]
    public void PreviewImport_matches_sp_blank_item_by_unique_name_specification_unit()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var existing = itemService.AddItem(new Item { Name = "Bearing", Specification = "M8", Unit = "EA", TargetQuantity = 1 });
        var service = database.CreateTsvService();

        var row = Assert.Single(service.PreviewImport("\tBearing\tM8\tEA\t\t2\t\t"));

        Assert.Equal(ItemTsvRowStatus.Update, row.Status);
        Assert.Equal(existing.Id, row.MatchedItemId);
    }

    [Fact]
    public void PreviewImport_marks_ambiguous_name_specification_unit_match_as_error()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        itemService.AddItem(new Item { Name = "Bearing", Specification = "M8", Unit = "EA", TargetQuantity = 1 });
        itemService.AddItem(new Item { Name = "Bearing", Specification = "M8", Unit = "EA", TargetQuantity = 2 });
        var service = database.CreateTsvService();

        var row = Assert.Single(service.PreviewImport("\tBearing\tM8\tEA\t\t2\t\t"));

        Assert.Equal(ItemTsvRowStatus.Error, row.Status);
        Assert.Contains("여러", row.ErrorMessage);
    }

    [Fact]
    public void PreviewImport_marks_inactive_item_match_as_conflict()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var inactive = itemService.AddItem(new Item { SpCode = "000123", Name = "Inactive", Unit = "EA", TargetQuantity = 1 });
        itemService.DeactivateItem(inactive.Id);
        var service = database.CreateTsvService();

        var row = Assert.Single(service.PreviewImport("SP000123\tInactive\t\tEA\t\t1\t\t"));

        Assert.Equal(ItemTsvRowStatus.Error, row.Status);
        Assert.Contains("비활성", row.ErrorMessage);
    }

    [Fact]
    public void Import_inserts_new_item_and_inventory_check_item_when_stock_is_present()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        var result = service.Import("SP000123\tBearing\tM8\tEA\t4\t10\t6\tDummy", new DateTime(2026, 8, 17));

        using var verify = database.CreateContext();
        var item = verify.Items.Single();
        var check = verify.InventoryChecks.Include(inventoryCheck => inventoryCheck.Items).Single();
        Assert.Equal(1, result.InsertedCount);
        Assert.Equal("000123", item.SpCode);
        Assert.Equal("Bearing", item.Name);
        Assert.Equal(10, item.TargetQuantity);
        Assert.Equal(new DateTime(2026, 8, 17), check.CheckDate);
        var checkItem = Assert.Single(check.Items);
        Assert.Equal(6, checkItem.StockQuantity);
        Assert.Equal(4, checkItem.PurchaseQuantity);
        Assert.Equal(10, checkItem.TargetQuantitySnapshot);
    }

    [Fact]
    public void Import_updates_existing_item_and_defaults_blank_purchase_quantity_to_zero()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var item = itemService.AddItem(new Item { SpCode = "000123", Name = "Old", Specification = "Old", Unit = "EA", TargetQuantity = 1 });
        var service = database.CreateTsvService();

        service.Import("SP000123\tNew\tM10\tBOX\t\t7\t2\tUpdated", new DateTime(2026, 8, 17));

        using var verify = database.CreateContext();
        var updated = verify.Items.Single(saved => saved.Id == item.Id);
        var checkItem = verify.InventoryCheckItems.Single();
        Assert.Equal("New", updated.Name);
        Assert.Equal("M10", updated.Specification);
        Assert.Equal("BOX", updated.Unit);
        Assert.Equal(7, updated.TargetQuantity);
        Assert.Equal("Updated", updated.Note);
        Assert.Equal(0, checkItem.PurchaseQuantity);
    }

    [Fact]
    public void Import_with_blank_stock_updates_only_item_without_inventory_check()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        service.Import("SP000123\tBearing\tM8\tEA\t1\t10\t\tDummy", new DateTime(2026, 8, 17));

        using var verify = database.CreateContext();
        Assert.Single(verify.Items);
        Assert.Empty(verify.InventoryChecks);
        Assert.Empty(verify.InventoryCheckItems);
    }

    [Fact]
    public void Import_rolls_back_when_any_row_has_error()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();
        var tsv = string.Join('\n',
        [
            "SP000123\tGood\tM8\tEA\t1\t10\t5\tDummy",
            "SPBAD\tBad\tM8\tEA\t1\t10\t5\tDummy"
        ]);

        Assert.Throws<InvalidOperationException>(() => service.Import(tsv, new DateTime(2026, 8, 17)));

        using var verify = database.CreateContext();
        Assert.Empty(verify.Items);
        Assert.Empty(verify.InventoryChecks);
        Assert.Empty(verify.InventoryCheckItems);
    }

    [Fact]
    public void Export_outputs_active_items_with_sp_prefix_and_latest_inventory_values()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateItemService();
        var checkService = database.CreateInventoryCheckService();
        var older = itemService.AddItem(new Item { SpCode = "000123", Name = "Bearing", Specification = "M8", Unit = "EA", TargetQuantity = 10, Note = "Dummy" });
        var noHistory = itemService.AddItem(new Item { Name = "No History", Unit = "BOX", TargetQuantity = 3 });
        var inactive = itemService.AddItem(new Item { SpCode = "999999", Name = "Inactive", TargetQuantity = 1 });
        itemService.DeactivateItem(inactive.Id);

        checkService.CreateInventoryCheck(new DateTime(2026, 8, 16), null, [new InventoryCheckEntry(older.Id, older.SpCode, older.Name, older.Specification, older.Unit, older.Category, older.TargetQuantity, 1, 9)]);
        checkService.CreateInventoryCheck(new DateTime(2026, 8, 17), null, [new InventoryCheckEntry(older.Id, older.SpCode, older.Name, older.Specification, older.Unit, older.Category, older.TargetQuantity, 4, 6)]);
        var service = database.CreateTsvService();

        var lines = service.Export().Split('\n');

        Assert.Equal(2, lines.Length);
        Assert.Equal("SP000123\tBearing\tM8\tEA\t6\t10\t4\tDummy", lines[0]);
        Assert.Equal("\tNo History\t\tBOX\t\t3\t\t", lines[1]);
    }

    [Fact]
    public void Export_can_include_header()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        var line = Assert.Single(service.Export(includeHeader: true).Split('\n'));

        Assert.Equal("SP CODE\t명칭\t규격\t단위\t요청수량\t적정수량\t재고수량\t비고", line);
    }

    [Fact]
    public void Tsv_round_trip_import_then_export_preserves_core_columns()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateTsvService();

        service.Import("SP000123\tBearing\tM8\tEA\t4\t10\t6\tDummy", new DateTime(2026, 8, 17));

        Assert.Equal("SP000123\tBearing\tM8\tEA\t4\t10\t6\tDummy", service.Export());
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

        public ItemTsvService CreateTsvService()
        {
            return new ItemTsvService(CreateContext);
        }

        public InventoryDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<InventoryDbContext>()
                .UseSqlite($"Data Source={_databasePath}")
                .Options;

            return new InventoryDbContext(options);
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
