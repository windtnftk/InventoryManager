using System.IO;
using System.Windows;
using InventoryManager.Services;
using Microsoft.Win32;

namespace InventoryManager.Views;

public partial class ItemTsvExportWindow : Window
{
    private readonly ItemTsvService _itemTsvService;

    public ItemTsvExportWindow()
        : this(new ItemTsvService())
    {
    }

    public ItemTsvExportWindow(ItemTsvService itemTsvService)
    {
        InitializeComponent();
        _itemTsvService = itemTsvService;
        RefreshTsv();
    }

    private void IncludeHeaderCheckBox_Click(object sender, RoutedEventArgs e)
    {
        RefreshTsv();
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(TsvTextBox.Text);
        StatusText.Text = "클립보드에 복사했습니다.";
    }

    private void SaveFileButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "TSV files (*.tsv)|*.tsv|Text files (*.txt)|*.txt|All files (*.*)|*.*",
            FileName = $"InventoryItems-{DateTime.Today:yyyyMMdd}.tsv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        File.WriteAllText(dialog.FileName, TsvTextBox.Text);
        StatusText.Text = "파일로 저장했습니다.";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void RefreshTsv()
    {
        TsvTextBox.Text = _itemTsvService.Export(IncludeHeaderCheckBox.IsChecked == true);
        var rowCount = string.IsNullOrWhiteSpace(TsvTextBox.Text)
            ? 0
            : TsvTextBox.Text.Split('\n').Length;
        StatusText.Text = $"{rowCount}개 행";
    }
}
