using System;
using Ankilingo.ViewModels;
using Avalonia.Controls;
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
        Unloaded += (_, _) => StopTimer();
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

    private void StopTimer() => _clockTimer.Stop();
}
