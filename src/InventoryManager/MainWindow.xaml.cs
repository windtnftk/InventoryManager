using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using InventoryManager.Models;
using InventoryManager.Services;
using InventoryManager.Views;

namespace InventoryManager;

public partial class MainWindow : Window
{
    private const string AllCategoriesText = "\uC804\uCCB4";

    private readonly ItemService _itemService = new();
    private readonly ObservableCollection<Item> _items = new();
    private readonly ObservableCollection<string> _categories = new();

    public MainWindow()
    {
        InitializeComponent();
        ItemsGrid.ItemsSource = _items;
        CategoryComboBox.ItemsSource = _categories;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        LoadCategories();
        LoadItems();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ItemEditWindow(unitOptions: _itemService.GetUnits(), categoryOptions: _itemService.GetCategories()) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        TryRun(() =>
        {
            var added = _itemService.AddItem(dialog.ItemResult);
            LoadCategories();
            LoadItems();
            SelectItem(added.Id);
            StatusText.Text = "\uD488\uBAA9\uC774 \uCD94\uAC00\uB418\uC5C8\uC2B5\uB2C8\uB2E4.";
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
            MessageBox.Show(this, "\uBE44\uD65C\uC131\uD654\uD560 \uD488\uBAA9\uC744 \uC120\uD0DD\uD558\uC138\uC694.", "\uD488\uBAA9 \uC120\uD0DD", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            this,
            $"\uC120\uD0DD\uD55C \uD488\uBAA9 '{selected.Name}'\uC744 \uBE44\uD65C\uC131\uD654\uD558\uC2DC\uACA0\uC2B5\uB2C8\uAE4C?",
            "\uBE44\uD65C\uC131\uD654 \uD655\uC778",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        TryRun(() =>
        {
            _itemService.DeactivateItem(selected.Id);
            LoadCategories();
            LoadItems();
            StatusText.Text = "\uD488\uBAA9\uC774 \uBE44\uD65C\uC131\uD654\uB418\uC5C8\uC2B5\uB2C8\uB2E4.";
        });
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        LoadCategories();
        LoadItems();
    }

    private void InventoryCheckButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new InventoryCheckWindow { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            StatusText.Text = "\uC7AC\uACE0\uC870\uC0AC\uAC00 \uC800\uC7A5\uB418\uC5C8\uC2B5\uB2C8\uB2E4.";
        }
    }

    private void InventoryCheckHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new InventoryCheckHistoryWindow { Owner = this };
        dialog.ShowDialog();
    }

    private void TsvImportButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ItemTsvImportWindow { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            LoadCategories();
            LoadItems();
            StatusText.Text = "TSV 가져오기가 완료되었습니다.";
        }
    }

    private void TsvExportButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ItemTsvExportWindow { Owner = this };
        dialog.ShowDialog();
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        LoadItems();
    }

    private void PrioritizeCriticalCheckBox_Click(object sender, RoutedEventArgs e)
    {
        LoadItems();
    }

    private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            LoadItems();
            e.Handled = true;
        }
    }

    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        SpCodeSearchTextBox.Clear();
        NameSearchTextBox.Clear();
        SpecificationSearchTextBox.Clear();
        CategoryComboBox.SelectedItem = AllCategoriesText;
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
            MessageBox.Show(this, "\uC218\uC815\uD560 \uD488\uBAA9\uC744 \uC120\uD0DD\uD558\uC138\uC694.", "\uD488\uBAA9 \uC120\uD0DD", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new ItemEditWindow(selected, _itemService.GetUnits(), _itemService.GetCategories()) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        TryRun(() =>
        {
            _itemService.UpdateItem(selected.Id, dialog.ItemResult);
            LoadCategories();
            LoadItems();
            SelectItem(selected.Id);
            StatusText.Text = "\uD488\uBAA9\uC774 \uC218\uC815\uB418\uC5C8\uC2B5\uB2C8\uB2E4.";
        });
    }

    private void LoadCategories()
    {
        TryRun(() =>
        {
            var currentCategory = GetSelectedCategory();

            _categories.Clear();
            _categories.Add(AllCategoriesText);

            foreach (var category in _itemService.GetCategories())
            {
                _categories.Add(category);
            }

            CategoryComboBox.SelectedItem = currentCategory is not null && _categories.Contains(currentCategory)
                ? currentCategory
                : AllCategoriesText;
        });
    }

    private void LoadItems()
    {
        TryRun(() =>
        {
            _items.Clear();
            foreach (var item in _itemService.GetActiveItems(
                SpCodeSearchTextBox.Text,
                NameSearchTextBox.Text,
                SpecificationSearchTextBox.Text,
                GetSelectedCategory(),
                PrioritizeCriticalCheckBox.IsChecked == true))
            {
                _items.Add(item);
            }

            ItemCountText.Text = $"{_items.Count}\uAC1C \uD488\uBAA9";
            StatusText.Text = "\uC900\uBE44\uB428";
        });
    }

    private string? GetSelectedCategory()
    {
        var selectedCategory = CategoryComboBox.SelectedItem as string;
        return selectedCategory == AllCategoriesText ? null : selectedCategory;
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

    private void DigitsOnlyTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private void DigitsOnlyTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.DataObject.GetDataPresent(DataFormats.Text))
        {
            e.CancelCommand();
            return;
        }

        var text = e.DataObject.GetData(DataFormats.Text) as string;
        if (text is null || !text.All(char.IsDigit))
        {
            e.CancelCommand();
        }
    }
}
