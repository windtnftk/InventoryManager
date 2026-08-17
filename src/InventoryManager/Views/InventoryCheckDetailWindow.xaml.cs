using System.Windows;
using InventoryManager.Services;

namespace InventoryManager.Views;

public partial class InventoryCheckDetailWindow : Window
{
    private readonly int _inventoryCheckId;
    private readonly InventoryCheckService _inventoryCheckService;

    public InventoryCheckDetailWindow(int inventoryCheckId, InventoryCheckService inventoryCheckService)
    {
        InitializeComponent();
        _inventoryCheckId = inventoryCheckId;
        _inventoryCheckService = inventoryCheckService;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var detail = _inventoryCheckService.GetInventoryCheckDetail(_inventoryCheckId);
            TitleText.Text = $"{detail.CheckDate:yyyy-MM-dd} \uC7AC\uACE0\uC870\uC0AC";
            NoteTextBox.Text = detail.Note;
            DetailItemsGrid.ItemsSource = detail.Items;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "\uC7AC\uACE0\uC870\uC0AC \uC0C1\uC138", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
        }
    }
}
