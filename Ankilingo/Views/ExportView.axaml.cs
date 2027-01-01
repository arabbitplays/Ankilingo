using Ankilingo.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Ankilingo.Views;

public partial class ExportView : UserControl
{
    public ExportView()
    {
        InitializeComponent();
    }

    private async void PickFile_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ExportViewModel viewModel)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export to CSV",
            SuggestedFileName = "ankilingo-export.csv",
            DefaultExtension = "csv",
            ShowOverwritePrompt = true,
            FileTypeChoices =
            [
                new FilePickerFileType("CSV file") { Patterns = ["*.csv"] },
            ],
        });

        if (file is not null)
        {
            viewModel.ExportPath = file.Path.LocalPath;
        }
    }
}
