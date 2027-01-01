using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Ankilingo.ViewModels;

namespace Ankilingo.Views;

public partial class NoteEditView : UserControl
{
    private NoteEditViewModel? _viewModel;
    private CancellationTokenSource? _confirmationCts;

    public NoteEditView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
            _viewModel.NoteCreated -= OnNoteCreated;

        _viewModel = DataContext as NoteEditViewModel;
        if (_viewModel is not null)
            _viewModel.NoteCreated += OnNoteCreated;
    }

    private async void OnNoteCreated()
    {
        _confirmationCts?.Cancel();
        _confirmationCts?.Dispose();
        var cts = new CancellationTokenSource();
        _confirmationCts = cts;

        if (this.FindControl<TextBlock>("ConfirmationText") is not { } text)
            return;

        text.Text = _viewModel?.ConfirmationMessage ?? text.Text;
        text.Opacity = 1;

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), cts.Token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested)
            return;

        // Fades out through the opacity transition defined in XAML.
        text.Opacity = 0;
        if (_viewModel is not null)
            _viewModel.ShowConfirmation = false;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is NoteEditViewModel viewModel)
        {
            viewModel.Leave();
            viewModel.NoteCreated -= OnNoteCreated;
        }

        _confirmationCts?.Cancel();
        _confirmationCts?.Dispose();
        _confirmationCts = null;
        _viewModel = null;

        base.OnDetachedFromVisualTree(e);
    }
}
