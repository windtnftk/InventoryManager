namespace InventoryManager.Data;

public static class DatabaseInitializer
{
    public static void EnsureDatabaseCreated()
    {
        using var db = new InventoryDbContext();
        db.Database.EnsureCreated();
    }
}
