using System.Windows;
using InventoryManager.Data;

namespace InventoryManager;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DatabasePathText.Text = $"Database: {DatabasePathProvider.GetDatabasePath()}";
    }
}
