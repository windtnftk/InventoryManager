using System.Collections.ObjectModel;
using System.Windows;
using InventoryManager.Services;

namespace InventoryManager.Views;

public partial class ItemTsvImportWindow : Window
{
    private readonly ItemTsvService _itemTsvService;
    private readonly ObservableCollection<ItemTsvPreviewRow> _previewRows = new();

    public ItemTsvImportWindow()
        : this(new ItemTsvService())
    {
    }

    public ItemTsvImportWindow(ItemTsvService itemTsvService)
    {
        InitializeComponent();
        _itemTsvService = itemTsvService;
        CheckDatePicker.SelectedDate = DateTime.Today;
        PreviewGrid.ItemsSource = _previewRows;
        UpdateSummary();
    }

    private void PreviewButton_Click(object sender, RoutedEventArgs e)
    {
        LoadPreview();
    }

    private void RegisterButton_Click(object sender, RoutedEventArgs e)
    {
        if (CheckDatePicker.SelectedDate is null)
        {
            MessageBox.Show(this, "조사일을 선택하세요.", "TSV 가져오기", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LoadPreview();
        if (_previewRows.Count == 0)
        {
            MessageBox.Show(this, "등록할 TSV 데이터가 없습니다.", "TSV 가져오기", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_previewRows.Any(row => row.Status == ItemTsvRowStatus.Error))
        {
            MessageBox.Show(this, "오류 행이 있어 등록할 수 없습니다.", "TSV 가져오기", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var result = _itemTsvService.Import(TsvTextBox.Text, CheckDatePicker.SelectedDate.Value);
            MessageBox.Show(
                this,
                $"등록 완료: 신규 {result.InsertedCount}, 업데이트 {result.UpdatedCount}, 재고 {result.InventoryItemCount}",
                "TSV 가져오기",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "TSV 가져오기", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void LoadPreview()
    {
        try
        {
            _previewRows.Clear();
            foreach (var row in _itemTsvService.PreviewImport(TsvTextBox.Text))
            {
                _previewRows.Add(row);
            }

            UpdateSummary();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "TSV 가져오기", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UpdateSummary()
    {
        var newCount = _previewRows.Count(row => row.Status == ItemTsvRowStatus.New);
        var updateCount = _previewRows.Count(row => row.Status == ItemTsvRowStatus.Update);
        var errorCount = _previewRows.Count(row => row.Status == ItemTsvRowStatus.Error);
        SummaryText.Text = $"전체 {_previewRows.Count} / 신규 {newCount} / 업데이트 {updateCount} / 오류 {errorCount}";
    }
}
