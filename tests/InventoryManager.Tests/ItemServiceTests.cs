using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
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
            PartCode = " PART-001 ",
            SpCode = " SP-001 ",
            Name = " Bolt ",
            Specification = " M6 ",
            Unit = "EA",
            TargetQuantity = 12,
            Category = "Hardware",
            Note = "Dummy data only"
        });

        using var verify = database.CreateContext();
        var saved = verify.Items.Single();

        Assert.True(saved.IsActive);
        Assert.Equal("PART-001", saved.PartCode);
        Assert.Equal("SP-001", saved.SpCode);
        Assert.Equal("Bolt", saved.Name);
        Assert.Equal("M6", saved.Specification);
        Assert.Equal(12, saved.TargetQuantity);
        Assert.NotEqual(default, saved.CreatedAt);
        Assert.NotEqual(default, saved.UpdatedAt);
        Assert.Equal(saved.Id, item.Id);
    }

    [Fact]
    public void UpdateItem_changes_editable_fields_and_preserves_created_at()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var original = service.AddItem(new Item
        {
            PartCode = "PART-001",
            Name = "Bolt",
            Unit = "EA",
            TargetQuantity = 10
        });

        var originalCreatedAt = original.CreatedAt;
        var originalUpdatedAt = original.UpdatedAt;

        service.UpdateItem(original.Id, new Item
        {
            PartCode = "PART-002",
            SpCode = "SP-002",
            Name = "Nut",
            Specification = "M8",
            Unit = "BOX",
            TargetQuantity = 7,
            Category = "Hardware",
            Note = "Updated dummy data"
        });

        using var verify = database.CreateContext();
        var updated = verify.Items.Single();

        Assert.Equal("PART-002", updated.PartCode);
        Assert.Equal("SP-002", updated.SpCode);
        Assert.Equal("Nut", updated.Name);
        Assert.Equal("M8", updated.Specification);
        Assert.Equal("BOX", updated.Unit);
        Assert.Equal(7, updated.TargetQuantity);
        Assert.Equal("Hardware", updated.Category);
        Assert.Equal("Updated dummy data", updated.Note);
        Assert.Equal(originalCreatedAt, updated.CreatedAt);
        Assert.True(updated.UpdatedAt >= originalUpdatedAt);
    }

    [Fact]
    public void DeactivateItem_keeps_row_but_excludes_it_from_active_items()
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();
        var item = service.AddItem(new Item
        {
            PartCode = "PART-001",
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

    [Theory]
    [InlineData("", "Name", 1)]
    [InlineData("PART-001", "", 1)]
    [InlineData("PART-001", "Name", -1)]
    public void AddItem_rejects_invalid_input(string partCode, string name, int targetQuantity)
    {
        using var database = TestDatabase.Create();
        var service = database.CreateService();

        Assert.Throws<ArgumentException>(() => service.AddItem(new Item
        {
            PartCode = partCode,
            Name = name,
            TargetQuantity = targetQuantity
        }));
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
