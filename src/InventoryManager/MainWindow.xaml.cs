using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using InventoryManager.Models;
using InventoryManager.Services;
using InventoryManager.Views;

namespace InventoryManager;

public partial class MainWindow : Window
{
    private readonly ItemService _itemService = new();
    private readonly ObservableCollection<Item> _items = new();

    public MainWindow()
    {
        InitializeComponent();
        ItemsGrid.ItemsSource = _items;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        LoadItems();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ItemEditWindow { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        TryRun(() =>
        {
            var added = _itemService.AddItem(dialog.ItemResult);
            LoadItems();
            SelectItem(added.Id);
            StatusText.Text = "Item added.";
        });
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        EditSelectedItem();
    }

    private void DeactivateButton_Click(object sender, RoutedEventArgs e)
    {
        if (ItemsGrid.SelectedItem is not Item selected)
        {
            MessageBox.Show(this, "Select an item to deactivate.", "No item selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            this,
            $"Deactivate '{selected.PartCode} - {selected.Name}'?",
            "Confirm deactivation",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        TryRun(() =>
        {
            _itemService.DeactivateItem(selected.Id);
            LoadItems();
            StatusText.Text = "Item deactivated.";
        });
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        LoadItems();
    }

    private void ItemsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsGrid.SelectedItem is Item)
        {
            EditSelectedItem();
        }
    }

    private void EditSelectedItem()
    {
        if (ItemsGrid.SelectedItem is not Item selected)
        {
            MessageBox.Show(this, "Select an item to edit.", "No item selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new ItemEditWindow(selected) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        TryRun(() =>
        {
            _itemService.UpdateItem(selected.Id, dialog.ItemResult);
            LoadItems();
            SelectItem(selected.Id);
            StatusText.Text = "Item updated.";
        });
    }

    private void LoadItems()
    {
        TryRun(() =>
        {
            _items.Clear();
            foreach (var item in _itemService.GetActiveItems())
            {
                _items.Add(item);
            }

            ItemCountText.Text = $"{_items.Count} active item(s)";
            StatusText.Text = "Ready.";
        });
    }

    private void SelectItem(int itemId)
    {
        var item = _items.FirstOrDefault(candidate => candidate.Id == itemId);
        if (item is null)
        {
            return;
        }

        ItemsGrid.SelectedItem = item;
        ItemsGrid.ScrollIntoView(item);
    }

    private void TryRun(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "InventoryManager", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
