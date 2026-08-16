using System.Windows;
using InventoryManager.Models;
using InventoryManager.Services;

namespace InventoryManager.Views;

public partial class ItemEditWindow : Window
{
    public ItemEditWindow(Item? item = null)
    {
        InitializeComponent();

        ItemResult = item is null ? new Item() : Clone(item);
        Title = item is null ? "Add Item" : "Edit Item";
        TitleText.Text = Title;

        PartCodeTextBox.Text = ItemResult.PartCode;
        SpCodeTextBox.Text = ItemResult.SpCode;
        NameTextBox.Text = ItemResult.Name;
        SpecificationTextBox.Text = ItemResult.Specification;
        UnitTextBox.Text = ItemResult.Unit;
        TargetQuantityTextBox.Text = ItemResult.TargetQuantity.ToString("0");
        CategoryTextBox.Text = ItemResult.Category;
        NoteTextBox.Text = ItemResult.Note;

        Loaded += (_, _) => PartCodeTextBox.Focus();
    }

    public Item ItemResult { get; private set; }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TargetQuantityTextBox.Text.Trim(), out var targetQuantity) || targetQuantity < 0)
        {
            MessageBox.Show(this, "Target Quantity must be an integer greater than or equal to 0.", "Invalid item", MessageBoxButton.OK, MessageBoxImage.Warning);
            TargetQuantityTextBox.Focus();
            TargetQuantityTextBox.SelectAll();
            return;
        }

        var item = Clone(ItemResult);
        item.PartCode = PartCodeTextBox.Text;
        item.SpCode = SpCodeTextBox.Text;
        item.Name = NameTextBox.Text;
        item.Specification = SpecificationTextBox.Text;
        item.Unit = UnitTextBox.Text;
        item.TargetQuantity = targetQuantity;
        item.Category = CategoryTextBox.Text;
        item.Note = NoteTextBox.Text;

        try
        {
            ItemService.Validate(item);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, "Invalid item", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            IsActive = item.IsActive,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt
        };
    }
}
