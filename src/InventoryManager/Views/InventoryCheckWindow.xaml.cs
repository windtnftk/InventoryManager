using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using InventoryManager.Models;
using InventoryManager.Services;

namespace InventoryManager.Views;

public partial class InventoryCheckWindow : Window
{
    private const string AllCategoriesText = "\uC804\uCCB4";

    private readonly InventoryCheckService _inventoryCheckService;
    private readonly ObservableCollection<InventoryCheckRowViewModel> _items = new();
    private readonly ObservableCollection<string> _categories = new();
    private ICollectionView? _itemsView;
    private DateTime? _initialCheckDate;
    private bool _saveCompleted;
    private bool _closeConfirmed;

    public InventoryCheckWindow()
        : this(new InventoryCheckService())
    {
    }

    public InventoryCheckWindow(InventoryCheckService inventoryCheckService)
    {
        InitializeComponent();
        _inventoryCheckService = inventoryCheckService;
        CheckDatePicker.SelectedDate = DateTime.Today;
        _initialCheckDate = CheckDatePicker.SelectedDate;
        CheckItemsGrid.ItemsSource = _items;
        CategoryComboBox.ItemsSource = _categories;
        _items.CollectionChanged += (_, _) => UpdateProgress();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        LoadItems();
    }

    private void LoadItems()
    {
        LoadCategories();

        _items.Clear();
        foreach (var entry in _inventoryCheckService.GetActiveItemsForCheck(PrioritizeCriticalCheckBox.IsChecked == true))
        {
            var row = new InventoryCheckRowViewModel(entry);
            row.PropertyChanged += InventoryCheckRow_PropertyChanged;
            _items.Add(row);
        }

        _itemsView = CollectionViewSource.GetDefaultView(_items);
        _itemsView.Filter = MatchesFilter;
        ApplySort();
        UpdateRowCount();
        UpdateProgress();
    }

    private void InventoryCheckRow_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InventoryCheckRowViewModel.IsConfirmed)
            || e.PropertyName == nameof(InventoryCheckRowViewModel.HasComparableStockChange))
        {
            UpdateProgress();
        }
    }

    private void LoadCategories()
    {
        var currentCategory = GetSelectedCategory();

        _categories.Clear();
        _categories.Add(AllCategoriesText);

        foreach (var category in _inventoryCheckService.GetCategoriesForCheck())
        {
            _categories.Add(category);
        }

        CategoryComboBox.SelectedItem = currentCategory is not null && _categories.Contains(currentCategory)
            ? currentCategory
            : AllCategoriesText;
    }

    private bool MatchesFilter(object value)
    {
        if (value is not InventoryCheckRowViewModel row)
        {
            return false;
        }

        var spCode = SpCodeSearchTextBox.Text.Trim();
        if (spCode.StartsWith("SP", StringComparison.OrdinalIgnoreCase))
        {
            spCode = spCode[2..];
        }

        if (spCode.Length > 0 && (row.SpCodeSnapshot is null || !row.SpCodeSnapshot.Contains(spCode, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var name = NameSearchTextBox.Text.Trim();
        if (name.Length > 0 && !row.NameSnapshot.Contains(name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var specification = SpecificationSearchTextBox.Text.Trim();
        if (specification.Length > 0 && (row.SpecificationSnapshot is null || !row.SpecificationSnapshot.Contains(specification, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var category = GetSelectedCategory();
        return category is null || row.CategorySnapshot == category;
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        ApplySearch();
    }

    private void PrioritizeCriticalCheckBox_Click(object sender, RoutedEventArgs e)
    {
        ApplySort();
        ApplySearch();
    }

    private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplySearch();
            e.Handled = true;
        }
    }

    private void ClearFilterButton_Click(object sender, RoutedEventArgs e)
    {
        SpCodeSearchTextBox.Clear();
        NameSearchTextBox.Clear();
        SpecificationSearchTextBox.Clear();
        CategoryComboBox.SelectedItem = AllCategoriesText;
        ApplySearch();
    }

    private void ApplySearch()
    {
        _itemsView?.Refresh();
        UpdateRowCount();
    }

    private void ApplySort()
    {
        if (_itemsView is null)
        {
            return;
        }

        _itemsView.SortDescriptions.Clear();
        if (PrioritizeCriticalCheckBox.IsChecked == true)
        {
            _itemsView.SortDescriptions.Add(new SortDescription(nameof(InventoryCheckRowViewModel.IsCritical), ListSortDirection.Descending));
        }

        _itemsView.SortDescriptions.Add(new SortDescription(nameof(InventoryCheckRowViewModel.SpCodeSnapshot), ListSortDirection.Ascending));
        _itemsView.SortDescriptions.Add(new SortDescription(nameof(InventoryCheckRowViewModel.NameSnapshot), ListSortDirection.Ascending));
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (CheckDatePicker.SelectedDate is null)
        {
            MessageBox.Show(this, "\uC870\uC0AC\uC77C\uC744 \uC120\uD0DD\uD558\uC138\uC694.", "\uC7AC\uACE0\uC870\uC0AC", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryCreateConfirmedEntries(out var entries))
        {
            return;
        }

        if (!ShowSaveReviewDialog(entries))
        {
            return;
        }

        try
        {
            _inventoryCheckService.CreateInventoryCheck(CheckDatePicker.SelectedDate.Value, NoteTextBox.Text, entries);
            MessageBox.Show(this, "\uC7AC\uACE0\uC870\uC0AC\uAC00 \uC800\uC7A5\uB418\uC5C8\uC2B5\uB2C8\uB2E4.", "\uC7AC\uACE0\uC870\uC0AC", MessageBoxButton.OK, MessageBoxImage.Information);
            _saveCompleted = true;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "\uC7AC\uACE0\uC870\uC0AC", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool TryCreateConfirmedEntries(out List<InventoryCheckEntry> entries)
    {
        entries = [];

        foreach (var row in _items)
        {
            if (!row.IsConfirmed)
            {
                continue;
            }

            if (!TryParseRequiredQuantity(row.StockQuantityText, out var stockQuantity))
            {
                MessageBox.Show(this, $"\uD655\uC778\uC7AC\uACE0\uB97C \uC785\uB825\uD558\uC138\uC694: {row.NameSnapshot}", "\uC7AC\uACE0\uC870\uC0AC", MessageBoxButton.OK, MessageBoxImage.Warning);
                CheckItemsGrid.SelectedItem = row;
                CheckItemsGrid.ScrollIntoView(row);
                return false;
            }

            if (!TryParseOptionalQuantity(row.PurchaseQuantityText, out var purchaseQuantity))
            {
                MessageBox.Show(this, $"\uAD6C\uB9E4\uC218\uB7C9\uC744 \uD655\uC778\uD558\uC138\uC694: {row.NameSnapshot}", "\uC7AC\uACE0\uC870\uC0AC", MessageBoxButton.OK, MessageBoxImage.Warning);
                CheckItemsGrid.SelectedItem = row;
                CheckItemsGrid.ScrollIntoView(row);
                return false;
            }

            entries.Add(row.ToEntry(stockQuantity, purchaseQuantity));
        }

        if (entries.Count == 0)
        {
            MessageBox.Show(this, "\uD655\uC778\uD55C \uD488\uBAA9\uC744 \uD558\uB098 \uC774\uC0C1 \uCCB4\uD06C\uD558\uC138\uC694.", "\uC7AC\uACE0\uC870\uC0AC", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        return true;
    }

    private bool ShowSaveReviewDialog(IReadOnlyList<InventoryCheckEntry> entries)
    {
        var reviewItems = entries.Select(InventoryCheckReviewItem.FromEntry).ToList();
        var changedCount = reviewItems.Count(item => item.ChangeStatus == "\uBCC0\uACBD");
        var unchangedCount = reviewItems.Count(item => item.ChangeStatus == "\uB3D9\uC77C");

        var dialog = new Window
        {
            Title = "\uC800\uC7A5 \uC804 \uAC80\uD1A0",
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 980,
            Height = 560,
            MinWidth = 820,
            MinHeight = 420
        };

        var root = new DockPanel { Margin = new Thickness(16) };
        dialog.Content = root;

        var header = new TextBlock
        {
            Text = $"\uD655\uC778 \uD488\uBAA9 {entries.Count} / \uC7AC\uACE0 \uBCC0\uACBD {changedCount} / \uC7AC\uACE0 \uB3D9\uC77C {unchangedCount}",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        var backButton = new Button { Content = "\uB3CC\uC544\uAC00\uAE30", Width = 100, IsCancel = true };
        var confirmButton = new Button { Content = "\uD655\uC778 \uBC0F \uC800\uC7A5", Width = 120, Margin = new Thickness(8, 0, 0, 0), IsDefault = true };
        backButton.Click += (_, _) => dialog.DialogResult = false;
        confirmButton.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(backButton);
        buttons.Children.Add(confirmButton);

        var grid = new DataGrid
        {
            ItemsSource = reviewItems,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            IsReadOnly = true,
            SelectionMode = DataGridSelectionMode.Single,
            SelectionUnit = DataGridSelectionUnit.FullRow
        };

        grid.Columns.Add(new DataGridTextColumn { Header = "SP CODE", Binding = new Binding(nameof(InventoryCheckReviewItem.DisplaySpCode)), Width = new DataGridLength(100) });
        grid.Columns.Add(new DataGridTextColumn { Header = "\uBA85\uCE6D", Binding = new Binding(nameof(InventoryCheckReviewItem.NameSnapshot)), Width = new DataGridLength(150) });
        grid.Columns.Add(new DataGridTextColumn { Header = "\uC774\uC804\uC7AC\uACE0", Binding = new Binding(nameof(InventoryCheckReviewItem.PreviousStockText)), Width = new DataGridLength(95) });
        grid.Columns.Add(new DataGridTextColumn { Header = "\uD655\uC778\uC7AC\uACE0", Binding = new Binding(nameof(InventoryCheckReviewItem.StockQuantity)), Width = new DataGridLength(95) });
        grid.Columns.Add(new DataGridTextColumn { Header = "\uC99D\uAC10", Binding = new Binding(nameof(InventoryCheckReviewItem.DeltaText)), Width = new DataGridLength(80) });
        grid.Columns.Add(new DataGridTextColumn { Header = "\uAD8C\uC7A5\uAD6C\uB9E4", Binding = new Binding(nameof(InventoryCheckReviewItem.RecommendedPurchaseText)), Width = new DataGridLength(95) });
        grid.Columns.Add(new DataGridTextColumn { Header = "\uAD6C\uB9E4\uC218\uB7C9", Binding = new Binding(nameof(InventoryCheckReviewItem.PurchaseQuantity)), Width = new DataGridLength(95) });
        grid.Columns.Add(new DataGridTextColumn { Header = "\uADDC\uACA9", Binding = new Binding(nameof(InventoryCheckReviewItem.SpecificationSnapshot)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "\uCE74\uD14C\uACE0\uB9AC", Binding = new Binding(nameof(InventoryCheckReviewItem.CategorySnapshot)), Width = new DataGridLength(110) });
        root.Children.Add(grid);

        return dialog.ShowDialog() == true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_saveCompleted || _closeConfirmed || !HasUnsavedChanges())
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "\uC800\uC7A5\uD558\uC9C0 \uC54A\uC740 \uBCC0\uACBD\uC0AC\uD56D\uC774 \uC788\uC2B5\uB2C8\uB2E4. \uC7AC\uACE0\uC870\uC0AC\uB97C \uC885\uB8CC\uD558\uC2DC\uACA0\uC2B5\uB2C8\uAE4C?",
            "\uC7AC\uACE0\uC870\uC0AC",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Yes)
        {
            _closeConfirmed = true;
            return;
        }

        e.Cancel = true;
    }

    private bool HasUnsavedChanges()
    {
        if (CheckDatePicker.SelectedDate?.Date != _initialCheckDate?.Date)
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(NoteTextBox.Text))
        {
            return true;
        }

        return _items.Any(item => item.HasUnsavedInput);
    }

    private void UpdateRowCount()
    {
        var visibleCount = _itemsView?.Cast<object>().Count() ?? _items.Count;
        RowCountText.Text = $"\uD45C\uC2DC {visibleCount} / \uC804\uCCB4 {_items.Count}";
    }

    private void UpdateProgress()
    {
        var confirmedCount = _items.Count(item => item.IsConfirmed);
        var stockChangedCount = _items.Count(item => item.HasComparableStockChange);
        ProgressText.Text = $"\uD655\uC778 {confirmedCount} / \uC804\uCCB4 {_items.Count}   \uC7AC\uACE0\uBCC0\uACBD {stockChangedCount}";
    }

    private string? GetSelectedCategory()
    {
        var selectedCategory = CategoryComboBox.SelectedItem as string;
        return selectedCategory == AllCategoriesText ? null : selectedCategory;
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

    public static bool TryParseRequiredQuantity(string? text, out int quantity)
    {
        return int.TryParse(text?.Trim(), out quantity) && quantity >= 0;
    }

    public static bool TryParseOptionalQuantity(string? text, out int? quantity)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            quantity = null;
            return true;
        }

        if (int.TryParse(text.Trim(), out var parsed) && parsed >= 0)
        {
            quantity = parsed;
            return true;
        }

        quantity = null;
        return false;
    }
}

public sealed class InventoryCheckRowViewModel : INotifyPropertyChanged
{
    private bool _isConfirmed;
    private string _stockQuantityText = string.Empty;
    private string _purchaseQuantityText = string.Empty;
    private string _recommendedPurchaseText = string.Empty;

    public InventoryCheckRowViewModel(InventoryCheckEntry entry)
    {
        ItemId = entry.ItemId;
        SpCodeSnapshot = entry.SpCodeSnapshot;
        NameSnapshot = entry.NameSnapshot;
        SpecificationSnapshot = entry.SpecificationSnapshot;
        UnitSnapshot = entry.UnitSnapshot;
        CategorySnapshot = entry.CategorySnapshot;
        TargetQuantitySnapshot = entry.TargetQuantitySnapshot;
        IsCritical = entry.IsCritical;
        PreviousStockQuantity = entry.PreviousStockQuantity;
        StockQuantityText = entry.StockQuantity?.ToString() ?? string.Empty;
        PurchaseQuantityText = entry.PurchaseQuantity?.ToString() ?? string.Empty;
        UpdateRecommendedPurchase();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public int ItemId { get; }
    public string? SpCodeSnapshot { get; }
    public string DisplaySpCode => ItemDisplay.FormatSpCode(SpCodeSnapshot);
    public string NameSnapshot { get; }
    public string? SpecificationSnapshot { get; }
    public string UnitSnapshot { get; }
    public string? CategorySnapshot { get; }
    public int TargetQuantitySnapshot { get; }
    public bool IsCritical { get; }
    public string DisplayCriticalStatus => IsCritical ? "\u2605" : string.Empty;
    public int? PreviousStockQuantity { get; }
    public string DisplayPreviousStockQuantity => PreviousStockQuantity?.ToString() ?? string.Empty;
    public bool HasComparableStockChange => PreviousStockQuantity.HasValue
        && InventoryCheckWindow.TryParseRequiredQuantity(StockQuantityText, out var stockQuantity)
        && stockQuantity != PreviousStockQuantity.Value;
    public bool HasUnsavedInput => IsConfirmed
        || !string.IsNullOrWhiteSpace(StockQuantityText)
        || !string.IsNullOrWhiteSpace(PurchaseQuantityText);

    public bool IsConfirmed
    {
        get => _isConfirmed;
        set
        {
            if (_isConfirmed == value)
            {
                return;
            }

            _isConfirmed = value;
            OnPropertyChanged(nameof(IsConfirmed));
            OnPropertyChanged(nameof(HasUnsavedInput));
        }
    }

    public string StockQuantityText
    {
        get => _stockQuantityText;
        set
        {
            if (_stockQuantityText == value)
            {
                return;
            }

            _stockQuantityText = value;
            OnPropertyChanged(nameof(StockQuantityText));
            OnPropertyChanged(nameof(HasComparableStockChange));
            OnPropertyChanged(nameof(HasUnsavedInput));
            IsConfirmed = !string.IsNullOrWhiteSpace(_stockQuantityText);
            UpdateRecommendedPurchase();
        }
    }

    public string PurchaseQuantityText
    {
        get => _purchaseQuantityText;
        set
        {
            if (_purchaseQuantityText == value)
            {
                return;
            }

            _purchaseQuantityText = value;

            OnPropertyChanged(nameof(PurchaseQuantityText));
            OnPropertyChanged(nameof(HasUnsavedInput));
        }
    }

    public string RecommendedPurchaseText
    {
        get => _recommendedPurchaseText;
        private set
        {
            if (_recommendedPurchaseText == value)
            {
                return;
            }

            _recommendedPurchaseText = value;
            OnPropertyChanged(nameof(RecommendedPurchaseText));
        }
    }

    public InventoryCheckEntry ToEntry(int stockQuantity, int? purchaseQuantity)
    {
        return new InventoryCheckEntry(
            ItemId,
            SpCodeSnapshot,
            NameSnapshot,
            SpecificationSnapshot,
            UnitSnapshot,
            CategorySnapshot,
            TargetQuantitySnapshot,
            stockQuantity,
            purchaseQuantity,
            IsCritical,
            PreviousStockQuantity);
    }

    private void UpdateRecommendedPurchase()
    {
        if (!InventoryCheckWindow.TryParseRequiredQuantity(StockQuantityText, out var stockQuantity))
        {
            RecommendedPurchaseText = string.Empty;
            return;
        }

        RecommendedPurchaseText = InventoryCheckService.CalculateRecommendedPurchase(TargetQuantitySnapshot, stockQuantity).ToString();
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed record InventoryCheckReviewItem(
    string DisplaySpCode,
    string NameSnapshot,
    string? SpecificationSnapshot,
    string? CategorySnapshot,
    string PreviousStockText,
    int StockQuantity,
    string DeltaText,
    string ChangeStatus,
    string RecommendedPurchaseText,
    int PurchaseQuantity)
{
    public static InventoryCheckReviewItem FromEntry(InventoryCheckEntry entry)
    {
        var stockQuantity = entry.StockQuantity!.Value;
        var purchaseQuantity = entry.PurchaseQuantity ?? 0;
        var recommendedPurchase = InventoryCheckService.CalculateRecommendedPurchase(entry.TargetQuantitySnapshot, stockQuantity);

        string deltaText;
        string changeStatus;
        if (entry.PreviousStockQuantity.HasValue)
        {
            var delta = stockQuantity - entry.PreviousStockQuantity.Value;
            deltaText = delta > 0 ? $"+{delta}" : delta.ToString();
            changeStatus = delta == 0 ? "\uB3D9\uC77C" : "\uBCC0\uACBD";
        }
        else
        {
            deltaText = string.Empty;
            changeStatus = "\uC2E0\uADDC";
        }

        return new InventoryCheckReviewItem(
            entry.DisplaySpCode,
            entry.NameSnapshot,
            entry.SpecificationSnapshot,
            entry.CategorySnapshot,
            entry.PreviousStockQuantity?.ToString() ?? string.Empty,
            stockQuantity,
            deltaText,
            changeStatus,
            recommendedPurchase.ToString(),
            purchaseQuantity);
    }
}
