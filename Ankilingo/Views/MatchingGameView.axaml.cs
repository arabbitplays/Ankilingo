using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ankilingo.ViewModels;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Ankilingo.Views;

public partial class MatchingGameView : UserControl
{
    private readonly DispatcherTimer _clockTimer;
    private readonly Dictionary<MatchingSlotViewModel, CancellationTokenSource> _slotAnimations = new();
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
            CancelAllSlotAnimations();
            _viewModel?.Cancel();
        };
        AttachedToVisualTree += (_, _) => Focus();
        KeyDown += OnKeyDown;
        Focusable = true;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        StopTimer();
        CancelAllSlotAnimations();
        if (_viewModel is not null)
        {
            _viewModel.Finished -= OnFinished;
            _viewModel.MatchedPairAnimationRequested -= OnMatchedPairAnimationRequested;
            _viewModel.WrongMatchAnimationRequested -= OnWrongMatchAnimationRequested;
        }

        _viewModel = DataContext as MatchingGameViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Finished += OnFinished;
            _viewModel.MatchedPairAnimationRequested += OnMatchedPairAnimationRequested;
            _viewModel.WrongMatchAnimationRequested += OnWrongMatchAnimationRequested;
            _clockTimer.Start();
        }
    }

    private void OnClockTick(object? sender, EventArgs e) => _viewModel?.Tick();

    private void OnFinished() => StopTimer();

    private void OnMatchedPairAnimationRequested(MatchingPairTransition transition)
    {
        foreach (MatchingSlotViewModel slot in transition.RefilledSlots)
        {
            _ = AnimateRefilledSlotAsync(slot);
        }

        _ = AnimateMatchedSlotAsync(transition.Front);
        _ = AnimateMatchedSlotAsync(transition.Back);
    }

    private void OnWrongMatchAnimationRequested(MatchingSlotViewModel front, MatchingSlotViewModel back)
    {
        _ = AnimateWrongMatchAsync(front, back);
    }

    private async Task AnimateRefilledSlotAsync(MatchingSlotViewModel slot)
    {
        Button? button = FindSlotButton(slot);
        if (button is null)
        {
            slot.SyncDisplayFromLogical();
            return;
        }

        // A refill can arrive while the slot is still fading out from its previous match.
        CancellationTokenSource animation = BeginSlotAnimation(slot);
        slot.SyncDisplayFromLogical();
        try
        {
            button.ClearValue(OpacityProperty);
            button.Opacity = 0;
            await ViewAnimations.FadeInAsync(button, cancellationToken: animation.Token);
        }
        catch (OperationCanceledException)
        {
            // A newer transition took over this slot.
        }
        catch
        {
            // Animation failures should never block gameplay.
        }
        finally
        {
            if (IsCurrentSlotAnimation(slot, animation))
            {
                button.ClearValue(OpacityProperty);
                EndSlotAnimation(slot, animation);
            }
            else
            {
                animation.Dispose();
            }
        }
    }

    private async Task AnimateMatchedSlotAsync(MatchingSlotViewModel slot)
    {
        Button? button = FindSlotButton(slot);
        if (button is null)
        {
            slot.SyncDisplayFromLogical();
            return;
        }

        CancellationTokenSource animation = BeginSlotAnimation(slot);
        bool displaySynced = false;
        try
        {
            button.ClearValue(OpacityProperty);

            // First sweep a shine across the matched button, then fade the whole button out slowly.
            await PlayShineAsync(button, animation.Token);
            animation.Token.ThrowIfCancellationRequested();
            await ViewAnimations.FadeOutAsync(button, cancellationToken: animation.Token);
            animation.Token.ThrowIfCancellationRequested();

            if (!IsCurrentSlotAnimation(slot, animation))
            {
                return;
            }

            slot.SyncDisplayFromLogical();
            displaySynced = true;

            // Fade the replacement button back in quickly, if the slot was refilled.
            if (slot.DisplayedHasCard)
            {
                button.Opacity = 0;
                await ViewAnimations.FadeInAsync(button, cancellationToken: animation.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // A refill animation replaced this transition.
        }
        catch
        {
            if (IsCurrentSlotAnimation(slot, animation) && !displaySynced)
            {
                slot.SyncDisplayFromLogical();
                displaySynced = true;
            }
        }
        finally
        {
            if (IsCurrentSlotAnimation(slot, animation))
            {
                if (!displaySynced)
                {
                    slot.SyncDisplayFromLogical();
                }

                button.ClearValue(OpacityProperty);
                EndSlotAnimation(slot, animation);
            }
            else
            {
                animation.Dispose();
            }
        }
    }

    private async Task AnimateWrongMatchAsync(MatchingSlotViewModel front, MatchingSlotViewModel back)
    {
        var flashes = new List<Task>();
        foreach (MatchingSlotViewModel slot in new[] { front, back })
        {
            Button? button = FindSlotButton(slot);
            if (button is null)
            {
                continue;
            }

            Border? overlay = button.GetVisualDescendants()
                .OfType<Border>()
                .FirstOrDefault(border => border.Classes.Contains("wrongOverlay"));
            if (overlay is not null)
            {
                flashes.Add(FlashWrongOverlayAsync(overlay));
            }
        }

        if (flashes.Count > 0)
        {
            await Task.WhenAll(flashes);
        }
    }

    private CancellationTokenSource BeginSlotAnimation(MatchingSlotViewModel slot)
    {
        if (_slotAnimations.Remove(slot, out CancellationTokenSource? previous))
        {
            previous.Cancel();
            previous.Dispose();
        }

        var animation = new CancellationTokenSource();
        _slotAnimations[slot] = animation;
        slot.IsTransitioning = true;
        return animation;
    }

    private bool IsCurrentSlotAnimation(MatchingSlotViewModel slot, CancellationTokenSource animation)
    {
        return _slotAnimations.TryGetValue(slot, out CancellationTokenSource? current) &&
               ReferenceEquals(current, animation);
    }

    private void EndSlotAnimation(MatchingSlotViewModel slot, CancellationTokenSource animation)
    {
        _slotAnimations.Remove(slot);
        slot.IsTransitioning = false;
        animation.Dispose();
    }

    private void CancelAllSlotAnimations()
    {
        foreach ((MatchingSlotViewModel slot, CancellationTokenSource animation) in _slotAnimations.ToArray())
        {
            animation.Cancel();
            animation.Dispose();
            slot.IsTransitioning = false;
        }

        _slotAnimations.Clear();
    }

    private static async Task FlashWrongOverlayAsync(Border overlay)
    {
        overlay.Opacity = 0;
        try
        {
            var animation = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(450),
                FillMode = FillMode.Forward,
                Easing = new LinearEasing(),
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 0d) } },
                    new KeyFrame { Cue = new Cue(0.16d), Setters = { new Setter(OpacityProperty, 1d) } },
                    new KeyFrame { Cue = new Cue(0.38d), Setters = { new Setter(OpacityProperty, 0.85d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 0d) } }
                }
            };

            await animation.RunAsync(overlay);
        }
        catch
        {
            // Animation failures should never block gameplay.
        }
        finally
        {
            overlay.Opacity = 0;
        }
    }

    private Button? FindSlotButton(MatchingSlotViewModel slot)
    {
        ItemsControl items = slot.IsFront ? FrontItems : BackItems;
        Control? container = items.ContainerFromIndex(slot.Index);
        Button? button = container as Button ??
                         container?.GetVisualDescendants().OfType<Button>().FirstOrDefault();
        if (button is not null)
        {
            return button;
        }

        return this.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(candidate => ReferenceEquals(candidate.DataContext, slot));
    }

    private static async Task PlayShineAsync(Button button, CancellationToken cancellationToken)
    {
        Border? shine = button.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("shineOverlay"));
        if (shine is null)
        {
            return;
        }

        double buttonWidth = button.Bounds.Width > 0 ? button.Bounds.Width : 420;
        double bandWidth = double.IsNaN(shine.Width) ? 110 : shine.Width;
        double bandHeight = double.IsNaN(shine.Height) ? 160 : shine.Height;
        double angleRadians = 25 * Math.PI / 180;
        double horizontalReach = (bandWidth * Math.Cos(angleRadians) + bandHeight * Math.Sin(angleRadians)) / 2;
        var startMargin = new Thickness(-bandWidth / 2 - horizontalReach, 0, 0, 0);
        var endMargin = new Thickness(buttonWidth - bandWidth / 2 + horizontalReach, 0, 0, 0);

        shine.Margin = startMargin;
        shine.Opacity = 1;
        try
        {
            var moveAnimation = new Animation
            {
                Duration = ViewAnimations.ShineDuration,
                FillMode = FillMode.Forward,
                Easing = new CubicEaseOut(),
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0d),
                        Setters = { new Setter(Border.MarginProperty, startMargin) }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1d),
                        Setters = { new Setter(Border.MarginProperty, endMargin) }
                    }
                }
            };

            await moveAnimation.RunAsync(shine, cancellationToken);
        }
        finally
        {
            shine.Opacity = 0;
            shine.Margin = startMargin;
        }
    }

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
