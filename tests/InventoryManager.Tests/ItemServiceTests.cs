using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using InventoryManager.Views;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Tests;

public sealed class ItemServiceTests
{
    [Fact]
    public void AddItem_saves_active_item_with_created_and_updated_timestamps()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            PartCode = " LEGACY-PART-001 ",
            SpCode = " 001 ",
            Name = " Bolt ",
            Specification = " M6 ",
            Unit = " EA ",
            TargetQuantity = 12,
            Category = " Hardware ",
            Note = " Dummy data only "
        });

        using var verify = database.CreateContext();
        var saved = verify.Items.Single();

        Assert.True(saved.IsActive);
        Assert.Equal(string.Empty, saved.PartCode);
        Assert.Equal("001", saved.SpCode);
        Assert.Equal("Bolt", saved.Name);
        Assert.Equal("M6", saved.Specification);
        Assert.Equal("EA", saved.Unit);
        Assert.Equal(12, saved.TargetQuantity);
        Assert.Equal("Hardware", saved.Category);
        Assert.Equal("Dummy data only", saved.Note);
        Assert.False(saved.IsCritical);
        Assert.NotEqual(default, saved.CreatedAt);
        Assert.NotEqual(default, saved.UpdatedAt);
        Assert.Equal(saved.Id, item.Id);
    }

    [Fact]
    public void AddItem_allows_empty_optional_fields_and_zero_target_quantity()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            Name = "Name Only",
            TargetQuantity = 0
        });

        using var verify = database.CreateContext();
        var saved = verify.Items.Single();

        Assert.Equal(string.Empty, saved.PartCode);
        Assert.Null(saved.SpCode);
        Assert.Equal("Name Only", saved.Name);
        Assert.Null(saved.Specification);
        Assert.Equal(string.Empty, saved.Unit);
        Assert.Equal(0, saved.TargetQuantity);
        Assert.Null(saved.Category);
        Assert.Null(saved.Note);
        Assert.False(saved.IsCritical);
        Assert.True(item.IsActive);
    }

    [Fact]
    public void UpdateItem_changes_editable_fields_preserves_part_code_and_created_at()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var original = service.AddItem(new Item
        {
            SpCode = "001",
            Name = "Bolt",
            Unit = "EA",
            TargetQuantity = 10
        });

        using (var setup = database.CreateContext())
        {
            var saved = setup.Items.Single();
            saved.PartCode = "LEGACY-PART-001";
            setup.SaveChanges();
        }

        var originalCreatedAt = original.CreatedAt;
        var originalUpdatedAt = original.UpdatedAt;

        service.UpdateItem(original.Id, new Item
        {
            PartCode = "IGNORED-PART",
            SpCode = "002",
            Name = "Nut",
            Specification = "M8",
            Unit = "BOX",
            TargetQuantity = 7,
            Category = "Hardware",
            Note = "Updated dummy data",
            IsCritical = true
        });

        using var verify = database.CreateContext();
        var updated = verify.Items.Single();

        Assert.Equal("LEGACY-PART-001", updated.PartCode);
        Assert.Equal("002", updated.SpCode);
        Assert.Equal("Nut", updated.Name);
        Assert.Equal("M8", updated.Specification);
        Assert.Equal("BOX", updated.Unit);
        Assert.Equal(7, updated.TargetQuantity);
        Assert.Equal("Hardware", updated.Category);
        Assert.Equal("Updated dummy data", updated.Note);
        Assert.True(updated.IsCritical);
        Assert.Equal(originalCreatedAt, updated.CreatedAt);
        Assert.True(updated.UpdatedAt >= originalUpdatedAt);
    }

    [Fact]
    public void AddItem_can_save_critical_item()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            Name = "Critical",
            TargetQuantity = 1,
            IsCritical = true
        });

        using var verify = database.CreateContext();
        Assert.True(verify.Items.Single(saved => saved.Id == item.Id).IsCritical);
    }

    [Fact]
    public void UpdateItem_changes_critical_from_true_to_false()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var item = service.AddItem(new Item
        {
            Name = "Critical",
            TargetQuantity = 1,
            IsCritical = true
        });

        service.UpdateItem(item.Id, new Item
        {
            Name = "Critical",
            TargetQuantity = 1,
            IsCritical = false
        });

        using var verify = database.CreateContext();
        Assert.False(verify.Items.Single().IsCritical);
    }

    [Fact]
    public void DeactivateItem_keeps_row_but_excludes_it_from_active_items()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var item = service.AddItem(new Item
        {
            Name = "Bolt",
            Unit = "EA",
            TargetQuantity = 10
        });

        service.DeactivateItem(item.Id);

        using var verify = database.CreateContext();
        var saved = verify.Items.Single();

        Assert.False(saved.IsActive);
        Assert.Empty(service.GetActiveItems());
    }

    [Fact]
    public void AddItem_rejects_missing_name()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        Assert.Throws<ArgumentException>(() => service.AddItem(new Item
        {
            SpCode = "001",
            TargetQuantity = 1
        }));
    }

    [Fact]
    public void AddItem_allows_missing_sp_code_specification_unit_category_and_note()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            Name = "Optional Fields Empty",
            TargetQuantity = 1
        });

        Assert.Equal("Optional Fields Empty", item.Name);
        Assert.Null(item.SpCode);
    }

    [Fact]
    public void AddItem_allows_positive_integer_target_quantity()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            Name = "Positive Quantity",
            TargetQuantity = 25
        });

        Assert.Equal(25, item.TargetQuantity);
    }

    [Fact]
    public void AddItem_rejects_negative_target_quantity()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        Assert.Throws<ArgumentException>(() => service.AddItem(new Item
        {
            Name = "Negative Quantity",
            TargetQuantity = -1
        }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("25")]
    [InlineData(" 3 ")]
    public void TryParseTargetQuantity_accepts_blank_zero_and_positive_integers(string text)
    {
        Assert.True(ItemEditWindow.TryParseTargetQuantity(text, out var quantity));
        Assert.True(quantity >= 0);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("3.14")]
    [InlineData("abc")]
    public void TryParseTargetQuantity_rejects_negative_decimal_and_text_input(string text)
    {
        Assert.False(ItemEditWindow.TryParseTargetQuantity(text, out _));
    }

    [Fact]
    public void AddItem_allows_null_sp_code()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            SpCode = null,
            Name = "Null SP",
            TargetQuantity = 1
        });

        Assert.Null(item.SpCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddItem_normalizes_blank_sp_code_to_null(string spCode)
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            SpCode = spCode,
            Name = "Blank SP",
            TargetQuantity = 1
        });

        Assert.Null(item.SpCode);
    }

    [Fact]
    public void AddItem_stores_numeric_sp_code_as_text_and_preserves_leading_zero()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            SpCode = "000361",
            Name = "Leading Zero SP",
            TargetQuantity = 1
        });

        Assert.Equal("000361", item.SpCode);
    }

    [Fact]
    public void AddItem_normalizes_sp_prefix_out_of_storage()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        var item = service.AddItem(new Item
        {
            SpCode = "SP123213",
            Name = "Prefixed SP",
            TargetQuantity = 1
        });

        Assert.Equal("123213", item.SpCode);
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("12A34")]
    [InlineData("DSA")]
    public void AddItem_rejects_non_numeric_sp_code(string spCode)
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        Assert.Throws<ArgumentException>(() => service.AddItem(new Item
        {
            SpCode = spCode,
            Name = "Invalid SP",
            TargetQuantity = 1
        }));
    }

    [Theory]
    [InlineData("123", "SP123")]
    [InlineData("000361", "SP000361")]
    [InlineData(null, "")]
    [InlineData("SP123", "SP123")]
    [InlineData("DSA", "DSA")]
    public void FormatSpCode_displays_prefix_only_when_needed(string? spCode, string expected)
    {
        Assert.Equal(expected, ItemDisplay.FormatSpCode(spCode));
    }

    [Fact]
    public void GetActiveItems_filters_by_sp_code()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(spCode: "001");

        Assert.Equal(["000001"], items.Select(item => item.SpCode));
    }

    [Fact]
    public void GetActiveItems_filters_by_name()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(name: "Pump");

        var item = Assert.Single(items);
        Assert.Equal("000001", item.SpCode);
    }

    [Fact]
    public void GetActiveItems_filters_by_specification()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(specification: "220V");

        var item = Assert.Single(items);
        Assert.Equal("000002", item.SpCode);
    }

    [Fact]
    public void GetActiveItems_does_not_search_part_code()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(name: "LEGACY-EQP-001");

        Assert.Empty(items);
    }

    [Fact]
    public void GetActiveItems_trims_search_fields_and_supports_partial_match()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(spCode: "  000  ");

        Assert.Equal(["000001", "000002", "000003"], items.Select(item => item.SpCode));
    }

    [Fact]
    public void GetActiveItems_filters_by_category()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(category: "Hardware");

        Assert.Equal(["000003"], items.Select(item => item.SpCode));
    }

    [Fact]
    public void GetActiveItems_combines_sp_code_and_name()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(spCode: "001", name: "Pump");

        var item = Assert.Single(items);
        Assert.Equal("000001", item.SpCode);
    }

    [Fact]
    public void GetActiveItems_combines_name_and_specification()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(name: "Drive", specification: "220V");

        var item = Assert.Single(items);
        Assert.Equal("000002", item.SpCode);
    }

    [Fact]
    public void GetActiveItems_combines_all_search_conditions_with_and()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems("001", "Pump", "Stainless", "Equipment");

        var item = Assert.Single(items);
        Assert.Equal("000001", item.SpCode);
    }

    [Fact]
    public void GetActiveItems_empty_search_returns_all_active_items()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems("   ", "   ", "   ");

        Assert.Equal(["000001", "000002", "000003"], items.Select(item => item.SpCode));
    }

    [Fact]
    public void GetActiveItems_empty_search_with_category_returns_category_items()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);

        var items = service.GetActiveItems(category: "Equipment");

        Assert.Equal(["000001", "000002"], items.Select(item => item.SpCode));
    }

    [Fact]
    public void GetActiveItems_prioritizes_critical_items_by_default()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var normal = service.AddItem(new Item { SpCode = "000001", Name = "Normal", TargetQuantity = 1 });
        var critical = service.AddItem(new Item { SpCode = "000002", Name = "Critical", TargetQuantity = 1, IsCritical = true });

        var items = service.GetActiveItems();

        Assert.Equal([critical.Id, normal.Id], items.Select(item => item.Id));
    }

    [Fact]
    public void GetActiveItems_uses_general_sort_when_critical_priority_is_off()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var normal = service.AddItem(new Item { SpCode = "000001", Name = "Normal", TargetQuantity = 1 });
        var critical = service.AddItem(new Item { SpCode = "000002", Name = "Critical", TargetQuantity = 1, IsCritical = true });

        var items = service.GetActiveItems(prioritizeCritical: false);

        Assert.Equal([normal.Id, critical.Id], items.Select(item => item.Id));
    }

    [Fact]
    public void GetActiveItems_combines_search_and_critical_priority()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var normal = service.AddItem(new Item
        {
            SpCode = "000001",
            Name = "Pump Normal",
            Specification = "Stainless",
            TargetQuantity = 1,
            Category = "Equipment"
        });
        var critical = service.AddItem(new Item
        {
            SpCode = "000002",
            Name = "Pump Critical",
            Specification = "Stainless",
            TargetQuantity = 1,
            Category = "Equipment",
            IsCritical = true
        });
        service.AddItem(new Item
        {
            SpCode = "000003",
            Name = "Other Critical",
            Specification = "Stainless",
            TargetQuantity = 1,
            Category = "Equipment",
            IsCritical = true
        });

        var items = service.GetActiveItems(name: "Pump", specification: "Stainless", category: "Equipment");

        Assert.Equal([critical.Id, normal.Id], items.Select(item => item.Id));
    }

    [Fact]
    public void GetActiveItems_excludes_inactive_critical_items()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var inactive = service.AddItem(new Item
        {
            Name = "Inactive Critical",
            TargetQuantity = 1,
            IsCritical = true
        });

        service.DeactivateItem(inactive.Id);

        Assert.Empty(service.GetActiveItems());
    }

    [Fact]
    public void GetActiveItems_excludes_inactive_items_from_search_results()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var inactive = service.AddItem(new Item
        {
            SpCode = "999999",
            Name = "Inactive Search Target",
            Unit = "EA",
            TargetQuantity = 1,
            Category = "Archive"
        });

        service.DeactivateItem(inactive.Id);

        Assert.Empty(service.GetActiveItems(name: "Inactive"));
        Assert.DoesNotContain("Archive", service.GetCategories());
    }

    [Fact]
    public void GetActiveItems_displays_blank_latest_values_when_item_has_no_inventory_check_history()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        service.AddItem(new Item { Name = "No History", TargetQuantity = 1 });

        var item = Assert.Single(service.GetActiveItems());

        Assert.Null(item.LatestStockQuantity);
        Assert.Null(item.LatestPurchaseQuantity);
        Assert.Null(item.LatestCheckDate);
        Assert.Equal(string.Empty, item.DisplayLatestStockQuantity);
        Assert.Equal(string.Empty, item.DisplayLatestPurchaseQuantity);
        Assert.Equal(string.Empty, item.DisplayLatestCheckDate);
    }

    [Fact]
    public void GetActiveItems_displays_latest_inventory_check_quantities_and_date()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Checked", TargetQuantity = 10 });

        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 17),
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 3, 7)]);

        var result = Assert.Single(itemService.GetActiveItems());

        Assert.Equal(3, result.LatestStockQuantity);
        Assert.Equal(7, result.LatestPurchaseQuantity);
        Assert.Equal(new DateTime(2026, 8, 17), result.LatestCheckDate);
        Assert.Equal("3", result.DisplayLatestStockQuantity);
        Assert.Equal("7", result.DisplayLatestPurchaseQuantity);
        Assert.Equal("2026-08-17", result.DisplayLatestCheckDate);
    }

    [Fact]
    public void GetActiveItems_selects_latest_check_date_for_latest_inventory_values()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Repeated", TargetQuantity = 10 });

        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 16),
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 1, 9)]);
        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 17),
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 2, 8)]);

        var result = Assert.Single(itemService.GetActiveItems());

        Assert.Equal(2, result.LatestStockQuantity);
        Assert.Equal(8, result.LatestPurchaseQuantity);
        Assert.Equal(new DateTime(2026, 8, 17), result.LatestCheckDate);
    }

    [Fact]
    public void GetActiveItems_selects_later_inventory_check_id_when_check_date_ties()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Tie Date", TargetQuantity = 10 });

        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 17),
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 1, 9)]);
        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 17),
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 4, 6)]);

        var result = Assert.Single(itemService.GetActiveItems());

        Assert.Equal(4, result.LatestStockQuantity);
        Assert.Equal(6, result.LatestPurchaseQuantity);
        Assert.Equal(new DateTime(2026, 8, 17), result.LatestCheckDate);
    }

    [Fact]
    public void GetActiveItems_selects_later_inventory_check_item_id_when_check_and_date_tie()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateService();
        var item = itemService.AddItem(new Item { Name = "Duplicate Detail", TargetQuantity = 10 });

        using (var setup = database.CreateContext())
        {
            var check = new InventoryCheck
            {
                CheckDate = new DateTime(2026, 8, 17),
                CreatedAt = DateTime.UtcNow,
                Items =
                [
                    new InventoryCheckItem
                    {
                        ItemId = item.Id,
                        NameSnapshot = item.Name,
                        UnitSnapshot = item.Unit,
                        TargetQuantitySnapshot = item.TargetQuantity,
                        StockQuantity = 1,
                        PurchaseQuantity = 9
                    },
                    new InventoryCheckItem
                    {
                        ItemId = item.Id,
                        NameSnapshot = item.Name,
                        UnitSnapshot = item.Unit,
                        TargetQuantitySnapshot = item.TargetQuantity,
                        StockQuantity = 5,
                        PurchaseQuantity = 5
                    }
                ]
            };
            setup.InventoryChecks.Add(check);
            setup.SaveChanges();
        }

        var result = Assert.Single(itemService.GetActiveItems());

        Assert.Equal(5, result.LatestStockQuantity);
        Assert.Equal(5, result.LatestPurchaseQuantity);
        Assert.Equal(new DateTime(2026, 8, 17), result.LatestCheckDate);
    }

    [Fact]
    public void GetActiveItems_displays_zero_latest_quantities_as_zero_not_blank()
    {
        using var database = TestDatabase.Create();
        var itemService = database.CreateService();
        var checkService = database.CreateInventoryCheckService();
        var item = itemService.AddItem(new Item { Name = "Zero Latest", TargetQuantity = 0 });

        checkService.CreateInventoryCheck(
            new DateTime(2026, 8, 17),
            null,
            [new InventoryCheckEntry(item.Id, item.SpCode, item.Name, item.Specification, item.Unit, item.Category, item.TargetQuantity, 0, 0)]);

        var result = Assert.Single(itemService.GetActiveItems());

        Assert.Equal(0, result.LatestStockQuantity);
        Assert.Equal(0, result.LatestPurchaseQuantity);
        Assert.Equal("0", result.DisplayLatestStockQuantity);
        Assert.Equal("0", result.DisplayLatestPurchaseQuantity);
    }

    [Fact]
    public void GetCategories_returns_active_non_empty_distinct_categories()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);
        service.AddItem(new Item
        {
            Name = "No Category",
            Unit = "EA",
            TargetQuantity = 1,
            Category = "   "
        });

        var categories = service.GetCategories();

        Assert.Equal(["Equipment", "Hardware"], categories);
    }

    [Fact]
    public void GetUnits_returns_active_non_empty_distinct_units()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        SeedSearchItems(service);
        service.AddItem(new Item
        {
            Name = "No Unit",
            Unit = "   ",
            TargetQuantity = 1
        });

        var units = service.GetUnits();

        Assert.Equal(["BOX", "EA"], units);
    }

    [Fact]
    public void AddItem_allows_new_unit_and_category_values()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        service.AddItem(new Item
        {
            Name = "New Options",
            Unit = "ROLL",
            TargetQuantity = 1,
            Category = "BEARING"
        });

        Assert.Contains("ROLL", service.GetUnits());
        Assert.Contains("BEARING", service.GetCategories());
    }

    private static void SeedSearchItems(ItemService service)
    {
        var pump = service.AddItem(new Item
        {
            SpCode = "000001",
            Name = "Pump Assembly",
            Specification = "Stainless 10L",
            Unit = "EA",
            TargetQuantity = 2,
            Category = "Equipment"
        });

        var motor = service.AddItem(new Item
        {
            SpCode = "000002",
            Name = "Drive Motor",
            Specification = "220V",
            Unit = "EA",
            TargetQuantity = 1,
            Category = "Equipment"
        });

        var bolt = service.AddItem(new Item
        {
            SpCode = "000003",
            Name = "Bolt Set",
            Specification = "M6",
            Unit = "BOX",
            TargetQuantity = 20,
            Category = "Hardware"
        });

        service.UpdateLegacyPartCodeForTest(pump.Id, "LEGACY-EQP-001");
        service.UpdateLegacyPartCodeForTest(motor.Id, "LEGACY-EQP-002");
        service.UpdateLegacyPartCodeForTest(bolt.Id, "LEGACY-HW-001");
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

        public ItemService CreateService()
        {
            return new ItemService(CreateContext);
        }

        public InventoryCheckService CreateInventoryCheckService()
        {
            return new InventoryCheckService(CreateContext);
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

file static class ItemServiceTestExtensions
{
    public static void UpdateLegacyPartCodeForTest(this ItemService service, int itemId, string partCode)
    {
        var contextFactoryField = typeof(ItemService).GetField("_contextFactory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?? throw new InvalidOperationException("Missing ItemService context factory.");

        var contextFactory = (Func<InventoryDbContext>)contextFactoryField.GetValue(service)!;
        using var db = contextFactory();
        var item = db.Items.Single(item => item.Id == itemId);
        item.PartCode = partCode;
        db.SaveChanges();
    }
}
