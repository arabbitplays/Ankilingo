using Ankilingo.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Ankilingo.Views;

public partial class ImportView : UserControl
{
    public ImportView()
    {
        InitializeComponent();
    }

    private async void PickFile_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ImportViewModel viewModel)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import notes",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Anki package or CSV") { Patterns = ["*.apkg", "*.csv"] },
                new FilePickerFileType("Anki package") { Patterns = ["*.apkg"] },
                new FilePickerFileType("CSV file") { Patterns = ["*.csv"] },
            ],
        });

        if (files.Count > 0)
        {
            viewModel.Import(files[0].Path.LocalPath);
        }
    }
}
