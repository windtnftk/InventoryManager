using System.IO;

namespace InventoryManager.Data;

public static class DatabasePathProvider
{
    public const string DatabaseFileName = "inventory.db";

    public static string GetDatabasePath()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "InventoryManager");

        Directory.CreateDirectory(folder);

        return Path.Combine(folder, DatabaseFileName);
    }
}
