using Avalonia;
using Avalonia.Controls;
using Ankilingo.ViewModels;

namespace Ankilingo.Views;

public partial class NoteEditView : UserControl
{
    public NoteEditView()
    {
        InitializeComponent();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is NoteEditViewModel viewModel)
            viewModel.Save();

        base.OnDetachedFromVisualTree(e);
    }
}
