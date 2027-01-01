using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Ankilingo.Views;

public partial class StandardGameView : UserControl
{
    private TopLevel? _topLevel;
    private StandardGameViewModel? _viewModel;

    public StandardGameView()
    {
        InitializeComponent();
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as StandardGameViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StandardGameViewModel.IsAnswerVisible) || _viewModel is null)
        {
            return;
        }

        if (_viewModel.IsAnswerVisible)
        {
            PlayAnswerFadeIn();
        }
        else
        {
            ResetAnswerOpacity();
        }
    }

    private void ResetAnswerOpacity()
    {
        AnswerContent.Opacity = 1;
        AnswerOptionsControl.Opacity = 1;
    }

    private void PlayAnswerFadeIn()
    {
        AnswerContent.Opacity = 0;
        AnswerOptionsControl.Opacity = 0;
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                await Task.WhenAll(
                    ViewAnimations.FadeInAsync(AnswerContent),
                    ViewAnimations.FadeInAsync(AnswerOptionsControl));
            }
            catch
            {
                ResetAnswerOpacity();
            }
        }, DispatcherPriority.Loaded);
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
