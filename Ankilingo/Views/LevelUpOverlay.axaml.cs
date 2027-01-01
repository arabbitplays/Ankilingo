using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Ankilingo.Models.Progression;
using Ankilingo.ViewModels;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;

namespace Ankilingo.Views;

public partial class LevelUpOverlay : UserControl
{
    private static readonly TimeSpan FillDuration = TimeSpan.FromMilliseconds(650);
    private static readonly TimeSpan PopDuration = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan RevealPause = TimeSpan.FromMilliseconds(160);

    private LevelUpViewModel? _viewModel;
    private CancellationTokenSource? _animationCts;

    public LevelUpOverlay()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Unloaded += (_, _) => CancelAnimation();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        CancelAnimation();

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as LevelUpViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            if (_viewModel.IsVisible)
            {
                StartAnimation(_viewModel);
            }
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_viewModel is null || e.PropertyName != nameof(LevelUpViewModel.IsVisible))
        {
            return;
        }

        if (_viewModel.IsVisible)
        {
            StartAnimation(_viewModel);
        }
        else
        {
            CancelAnimation();
        }
    }

    private void StartAnimation(LevelUpViewModel viewModel)
    {
        CancelAnimation();
        var cts = new CancellationTokenSource();
        _animationCts = cts;
        _ = RunTimelineAsync(viewModel, cts);
    }

    private void CancelAnimation()
    {
        _animationCts?.Cancel();
        _animationCts?.Dispose();
        _animationCts = null;
    }

    private async Task RunTimelineAsync(LevelUpViewModel viewModel, CancellationTokenSource cts)
    {
        CancellationToken token = cts.Token;
        try
        {
            var sequence = viewModel.Sequence;
            if (sequence.Count == 0)
            {
                ApplyFinalState(viewModel);
                return;
            }

            ApplyLevelVisuals(sequence[0].Level);
            LevelProgressBar.Value = sequence[0].StartFraction * 100d;
            ResetBadgeScale();

            foreach (LevelUpStep step in sequence)
            {
                token.ThrowIfCancellationRequested();

                ApplyLevelVisuals(step.Level);
                double startPercent = step.StartFraction * 100d;
                double endPercent = step.EndFraction * 100d;
                LevelProgressBar.Value = startPercent;

                await AnimateProgressBarAsync(startPercent, endPercent, token);

                if (step.LevelAfterFill is int nextLevel)
                {
                    token.ThrowIfCancellationRequested();
                    ApplyLevelVisuals(nextLevel);
                    await PlayBadgePopAsync(token);
                    await Task.Delay(RevealPause, token);
                }
            }

            if (ReferenceEquals(_animationCts, cts))
            {
                ApplyFinalState(viewModel);
            }
        }
        catch (OperationCanceledException)
        {
            // Overlay was dismissed or unloaded mid-animation.
        }
        catch
        {
            if (ReferenceEquals(_animationCts, cts))
            {
                ApplyFinalState(viewModel);
            }
        }
        finally
        {
            if (ReferenceEquals(_animationCts, cts))
            {
                _animationCts = null;
            }

            cts.Dispose();
        }
    }

    private void ApplyFinalState(LevelUpViewModel viewModel)
    {
        ApplyLevelVisuals(viewModel.FinalLevel);
        LevelProgressBar.Value = viewModel.FinalProgressPercent;
        ProgressLabel.Text = viewModel.ProgressNumbers;
        ResetBadgeScale();
        viewModel.SnapToFinal();
    }

    private void ApplyLevelVisuals(int level)
    {
        LevelNumberText.Text = level.ToString();
        LevelBorderImage.Source = LevelTierBorderImageConverter.LoadForLevel(level);
        LevelProgressBar.Foreground = LevelTiers.GetBrush(level);
    }

    private void ResetBadgeScale()
    {
        if (LevelBadge.RenderTransform is ScaleTransform scale)
        {
            scale.ScaleX = 1d;
            scale.ScaleY = 1d;
        }
    }

    private async Task AnimateProgressBarAsync(double fromPercent, double toPercent, CancellationToken token)
    {
        if (Math.Abs(toPercent - fromPercent) < 0.01d)
        {
            LevelProgressBar.Value = toPercent;
            return;
        }

        var animation = new Animation
        {
            Duration = FillDuration,
            FillMode = FillMode.Forward,
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0d),
                    Setters = { new Setter(RangeBase.ValueProperty, fromPercent) }
                },
                new KeyFrame
                {
                    Cue = new Cue(1d),
                    Setters = { new Setter(RangeBase.ValueProperty, toPercent) }
                }
            }
        };

        await animation.RunAsync(LevelProgressBar, token);
        LevelProgressBar.Value = toPercent;
    }

    private async Task PlayBadgePopAsync(CancellationToken token)
    {
        var animation = new Animation
        {
            Duration = PopDuration,
            FillMode = FillMode.Forward,
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0d),
                    Setters =
                    {
                        new Setter(ScaleTransform.ScaleXProperty, 1d),
                        new Setter(ScaleTransform.ScaleYProperty, 1d)
                    }
                },
                new KeyFrame
                {
                    Cue = new Cue(0.45d),
                    Setters =
                    {
                        new Setter(ScaleTransform.ScaleXProperty, 1.18d),
                        new Setter(ScaleTransform.ScaleYProperty, 1.18d)
                    }
                },
                new KeyFrame
                {
                    Cue = new Cue(1d),
                    Setters =
                    {
                        new Setter(ScaleTransform.ScaleXProperty, 1d),
                        new Setter(ScaleTransform.ScaleYProperty, 1d)
                    }
                }
            }
        };

        await animation.RunAsync(LevelBadge, token);
        ResetBadgeScale();
    }
}
