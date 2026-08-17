using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using InventoryManager.Services;

namespace InventoryManager.Views;

public partial class InventoryCheckHistoryWindow : Window
{
    private readonly InventoryCheckService _inventoryCheckService;
    private readonly ObservableCollection<InventoryCheckSummary> _checks = new();

    public InventoryCheckHistoryWindow()
        : this(new InventoryCheckService())
    {
    }

    public InventoryCheckHistoryWindow(InventoryCheckService inventoryCheckService)
    {
        InitializeComponent();
        _inventoryCheckService = inventoryCheckService;
        HistoryGrid.ItemsSource = _checks;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        LoadChecks();
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        LoadChecks(SearchDatePicker.SelectedDate);
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        SearchDatePicker.SelectedDate = null;
        LoadChecks();
    }

    private void DetailButton_Click(object sender, RoutedEventArgs e)
    {
        ShowSelectedDetail();
    }

    private void HistoryGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        ShowSelectedDetail();
    }

    private void LoadChecks(DateTime? checkDate = null)
    {
        try
        {
            _checks.Clear();
            foreach (var check in _inventoryCheckService.GetInventoryChecks(checkDate))
            {
                _checks.Add(check);
            }

            StatusText.Text = $"{_checks.Count}\uAC1C \uC870\uC0AC";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "\uC7AC\uACE0\uC870\uC0AC \uC774\uB825", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ShowSelectedDetail()
    {
        if (HistoryGrid.SelectedItem is not InventoryCheckSummary selected)
        {
            MessageBox.Show(this, "\uC0C1\uC138\uBCF4\uAE30\uD560 \uC870\uC0AC\uC774\uB825\uC744 \uC120\uD0DD\uD558\uC138\uC694.", "\uC7AC\uACE0\uC870\uC0AC \uC774\uB825", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var detailWindow = new InventoryCheckDetailWindow(selected.Id, _inventoryCheckService) { Owner = this };
        detailWindow.ShowDialog();
    }
}
