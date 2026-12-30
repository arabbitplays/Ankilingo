using Ankilingo.Models.progress;
using Ankilingo.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Ankilingo.Views;

public partial class StandardGameView : UserControl
{
    private TopLevel? _topLevel;

    public StandardGameView()
    {
        InitializeComponent();
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _topLevel = TopLevel.GetTopLevel(this);
        _topLevel?.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_topLevel is not null)
        {
            _topLevel.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            _topLevel = null;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not StandardGameViewModel viewModel)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Space:
                if (!viewModel.IsAnswerVisible)
                {
                    viewModel.ShowAnswerCommand.Execute(null);
                    e.Handled = true;
                }
                break;
            case Key.D1:
            case Key.NumPad1:
                Answer(viewModel, ProgressUpdate.RESET, e);
                break;
            case Key.D2:
            case Key.NumPad2:
                Answer(viewModel, ProgressUpdate.KEEP, e);
                break;
            case Key.D3:
            case Key.NumPad3:
                Answer(viewModel, ProgressUpdate.INCREASE, e);
                break;
            case Key.D4:
            case Key.NumPad4:
            case Key.Enter:
                Answer(viewModel, ProgressUpdate.STRONG_INCREASE, e);
                break;
            case Key.N:
                viewModel.EditNoteCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void OnEditNoteClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StandardGameViewModel viewModel)
            viewModel.EditNoteCommand.Execute(null);
    }

    private void OnDeleteNoteClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StandardGameViewModel viewModel)
            viewModel.DeleteNoteCommand.Execute(null);
    }

    private static void Answer(StandardGameViewModel viewModel, ProgressUpdate update, KeyEventArgs e)
    {
        if (!viewModel.IsAnswerVisible)
        {
            return;
        }

        viewModel.Answer(update);
        e.Handled = true;
    }
}
