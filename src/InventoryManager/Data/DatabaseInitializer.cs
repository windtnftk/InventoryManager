using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Data;

public static class DatabaseInitializer
{
    public static void EnsureDatabaseCreated(string? databasePath = null)
    {
        using var db = databasePath is null ? new InventoryDbContext() : new InventoryDbContext(databasePath);
        db.Database.EnsureCreated();
        EnsureSpCodeIsNullable(db);
        EnsureIsCriticalColumn(db);
        EnsureInventoryCheckTables(db);
    }

    private static void EnsureSpCodeIsNullable(InventoryDbContext db)
    {
        var connection = db.Database.GetDbConnection();
        connection.Open();

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA table_info('Items');";

            var shouldRebuild = false;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var columnName = reader.GetString(1);
                if (columnName != "SpCode")
                {
                    continue;
                }

                var isNotNull = reader.GetInt32(3) == 1;
                if (isNotNull)
                {
                    shouldRebuild = true;
                }

                break;
            }

            reader.Close();

            if (shouldRebuild)
            {
                RebuildItemsTableWithNullableSpCode(db);
            }
        }
        finally
        {
            connection.Close();
        }
    }

    private static void RebuildItemsTableWithNullableSpCode(InventoryDbContext db)
    {
        db.Database.ExecuteSqlRaw(
            """
            BEGIN TRANSACTION;

            ALTER TABLE Items RENAME TO Items_Old;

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
                IsCritical INTEGER NOT NULL DEFAULT 0,
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );

            INSERT INTO Items (
                Id,
                PartCode,
                SpCode,
                Name,
                Specification,
                Unit,
                TargetQuantity,
                Category,
                Note,
                IsCritical,
                IsActive,
                CreatedAt,
                UpdatedAt
            )
            SELECT
                Id,
                PartCode,
                SpCode,
                Name,
                Specification,
                Unit,
                TargetQuantity,
                Category,
                Note,
                0,
                IsActive,
                CreatedAt,
                UpdatedAt
            FROM Items_Old;

            DROP TABLE Items_Old;

            CREATE INDEX IX_Items_PartCode ON Items (PartCode);
            CREATE INDEX IX_Items_SpCode ON Items (SpCode);

            COMMIT;
            """);
    }

    private static void EnsureIsCriticalColumn(InventoryDbContext db)
    {
        var connection = db.Database.GetDbConnection();
        connection.Open();

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA table_info('Items');";

            var hasColumn = false;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (reader.GetString(1) == "IsCritical")
                {
                    hasColumn = true;
                    break;
                }
            }

            reader.Close();

            if (!hasColumn)
            {
                db.Database.ExecuteSqlRaw("ALTER TABLE Items ADD COLUMN IsCritical INTEGER NOT NULL DEFAULT 0;");
            }
        }
        finally
        {
            connection.Close();
        }
    }

    private static void EnsureInventoryCheckTables(InventoryDbContext db)
    {
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS InventoryChecks (
                Id INTEGER NOT NULL CONSTRAINT PK_InventoryChecks PRIMARY KEY AUTOINCREMENT,
                CheckDate TEXT NOT NULL,
                Note TEXT NULL,
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS InventoryCheckItems (
                Id INTEGER NOT NULL CONSTRAINT PK_InventoryCheckItems PRIMARY KEY AUTOINCREMENT,
                InventoryCheckId INTEGER NOT NULL,
                ItemId INTEGER NOT NULL,
                SpCodeSnapshot TEXT NULL,
                NameSnapshot TEXT NOT NULL,
                SpecificationSnapshot TEXT NULL,
                UnitSnapshot TEXT NOT NULL,
                CategorySnapshot TEXT NULL,
                TargetQuantitySnapshot INTEGER NOT NULL,
                StockQuantity INTEGER NOT NULL,
                PurchaseQuantity INTEGER NOT NULL,
                CONSTRAINT FK_InventoryCheckItems_InventoryChecks_InventoryCheckId
                    FOREIGN KEY (InventoryCheckId) REFERENCES InventoryChecks (Id) ON DELETE CASCADE,
                CONSTRAINT FK_InventoryCheckItems_Items_ItemId
                    FOREIGN KEY (ItemId) REFERENCES Items (Id) ON DELETE RESTRICT
            );

            CREATE INDEX IF NOT EXISTS IX_InventoryChecks_CheckDate ON InventoryChecks (CheckDate);
            CREATE INDEX IF NOT EXISTS IX_InventoryCheckItems_InventoryCheckId ON InventoryCheckItems (InventoryCheckId);
            CREATE INDEX IF NOT EXISTS IX_InventoryCheckItems_ItemId ON InventoryCheckItems (ItemId);
            """);
    }
}
