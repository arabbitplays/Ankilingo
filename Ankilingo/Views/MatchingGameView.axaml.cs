using System;
using Ankilingo.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Ankilingo.Views;

public partial class MatchingGameView : UserControl
{
    private readonly DispatcherTimer _clockTimer;
    private MatchingGameViewModel? _viewModel;

    public MatchingGameView()
    {
        InitializeComponent();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _clockTimer.Tick += OnClockTick;
        DataContextChanged += OnDataContextChanged;
        Unloaded += (_, _) =>
        {
            StopTimer();
            _viewModel?.Cancel();
        };
        AttachedToVisualTree += (_, _) => Focus();
        KeyDown += OnKeyDown;
        Focusable = true;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        StopTimer();
        if (_viewModel is not null)
        {
            _viewModel.Finished -= OnFinished;
        }

        _viewModel = DataContext as MatchingGameViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Finished += OnFinished;
            _clockTimer.Start();
        }
    }

    private void OnClockTick(object? sender, EventArgs e) => _viewModel?.Tick();

    private void OnFinished() => StopTimer();

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        int? frontIndex = e.Key switch
        {
            Key.D1 or Key.NumPad1 => 0,
            Key.D2 or Key.NumPad2 => 1,
            Key.D3 or Key.NumPad3 => 2,
            Key.D4 or Key.NumPad4 => 3,
            Key.D5 or Key.NumPad5 => 4,
            _ => null,
        };
        if (frontIndex is not null)
        {
            _viewModel.SelectFrontSlot(frontIndex.Value);
            e.Handled = true;
            return;
        }

        int? backIndex = e.Key switch
        {
            Key.D6 or Key.NumPad6 => 0,
            Key.D7 or Key.NumPad7 => 1,
            Key.D8 or Key.NumPad8 => 2,
            Key.D9 or Key.NumPad9 => 3,
            Key.D0 or Key.NumPad0 => 4,
            _ => null,
        };
        if (backIndex is not null)
        {
            _viewModel.SelectBackSlot(backIndex.Value);
            e.Handled = true;
        }
    }

    private void StopTimer() => _clockTimer.Stop();
}
