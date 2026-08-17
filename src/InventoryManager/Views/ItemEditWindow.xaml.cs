using System.Windows;
using System.Windows.Input;
using InventoryManager.Models;
using InventoryManager.Services;

namespace InventoryManager.Views;

public partial class ItemEditWindow : Window
{
    public ItemEditWindow(Item? item = null, IEnumerable<string>? unitOptions = null, IEnumerable<string>? categoryOptions = null)
    {
        InitializeComponent();

        ItemResult = item is null ? new Item() : Clone(item);
        Title = item is null ? "\uD488\uBAA9 \uCD94\uAC00" : "\uD488\uBAA9 \uC218\uC815";
        TitleText.Text = Title;

        UnitComboBox.ItemsSource = unitOptions?.ToList() ?? [];
        CategoryComboBox.ItemsSource = categoryOptions?.ToList() ?? [];

        SpCodeTextBox.Text = GetEditableSpCodeText(ItemResult.SpCode);
        NameTextBox.Text = ItemResult.Name;
        SpecificationTextBox.Text = ItemResult.Specification;
        UnitComboBox.Text = ItemResult.Unit;
        TargetQuantityTextBox.Text = ItemResult.TargetQuantity.ToString();
        CategoryComboBox.Text = ItemResult.Category;
        IsCriticalCheckBox.IsChecked = ItemResult.IsCritical;
        NoteTextBox.Text = ItemResult.Note;

        Loaded += (_, _) => SpCodeTextBox.Focus();
    }

    public Item ItemResult { get; private set; }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParseTargetQuantity(TargetQuantityTextBox.Text, out var targetQuantity))
        {
            MessageBox.Show(this, "\uC801\uC815\uC218\uB7C9\uC740 0 \uC774\uC0C1\uC758 \uC815\uC218\uB9CC \uC785\uB825\uD560 \uC218 \uC788\uC2B5\uB2C8\uB2E4.", "\uD488\uBAA9 \uC785\uB825 \uC624\uB958", MessageBoxButton.OK, MessageBoxImage.Warning);
            TargetQuantityTextBox.Focus();
            TargetQuantityTextBox.SelectAll();
            return;
        }

        var item = Clone(ItemResult);
        item.SpCode = SpCodeTextBox.Text;
        item.Name = NameTextBox.Text;
        item.Specification = SpecificationTextBox.Text;
        item.Unit = UnitComboBox.Text;
        item.TargetQuantity = targetQuantity;
        item.Category = CategoryComboBox.Text;
        item.IsCritical = IsCriticalCheckBox.IsChecked == true;
        item.Note = NoteTextBox.Text;

        try
        {
            ItemService.Validate(item);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, "\uD488\uBAA9 \uC785\uB825 \uC624\uB958", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ItemResult = item;
        DialogResult = true;
    }

    private static Item Clone(Item item)
    {
        return new Item
        {
            Id = item.Id,
            PartCode = item.PartCode,
            SpCode = item.SpCode,
            Name = item.Name,
            Specification = item.Specification,
            Unit = item.Unit,
            TargetQuantity = item.TargetQuantity,
            Category = item.Category,
            Note = item.Note,
            IsCritical = item.IsCritical,
            IsActive = item.IsActive,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt
        };
    }

    public static bool TryParseTargetQuantity(string? text, out int targetQuantity)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            targetQuantity = 0;
            return true;
        }

        return int.TryParse(text.Trim(), out targetQuantity) && targetQuantity >= 0;
    }

    private static string GetEditableSpCodeText(string? spCode)
    {
        if (string.IsNullOrWhiteSpace(spCode))
        {
            return string.Empty;
        }

        var normalized = spCode.Trim();
        if (normalized.StartsWith("SP", StringComparison.OrdinalIgnoreCase))
        {
            var suffix = normalized[2..];
            return suffix.All(char.IsDigit) ? suffix : normalized;
        }

        return normalized;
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
