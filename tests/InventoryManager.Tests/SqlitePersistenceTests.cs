using InventoryManager.Data;
using InventoryManager.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Tests;

public sealed class SqlitePersistenceTests
{
    [Fact]
    public void Item_can_be_inserted_selected_and_reloaded_from_sqlite_file()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), "InventoryManagerTests", $"{Guid.NewGuid():N}.db");
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

        try
        {
            using (var setup = CreateContext(databasePath))
            {
                setup.Database.EnsureDeleted();
                setup.Database.EnsureCreated();

                setup.Items.AddRange(
                    new Item
                    {
                        PartCode = "TEST-001",
                        SpCode = "SP-TEST-001",
                        Name = "Test Item 001",
                        Specification = "Temporary verification item",
                        Unit = "EA",
                        TargetQuantity = 10,
                        Category = "Test",
                        Note = "Dummy data only",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    },
                    new Item
                    {
                        PartCode = "TEST-002",
                        SpCode = "SP-TEST-002",
                        Name = "Test Item 002",
                        Unit = "BOX",
                        TargetQuantity = 3,
                        Category = "Test",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    });

                setup.SaveChanges();
            }

            using (var verify = CreateContext(databasePath))
            {
                var items = verify.Items.OrderBy(item => item.PartCode).ToList();

                Assert.True(File.Exists(databasePath));
                Assert.Equal(2, items.Count);
                Assert.Equal("TEST-001", items[0].PartCode);
                Assert.Equal("TEST-002", items[1].PartCode);
            }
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
}
