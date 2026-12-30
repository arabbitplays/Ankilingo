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
        _ = PlayMatchedTransitionAsync(transition);
    }

    private void OnWrongMatchAnimationRequested(MatchingSlotViewModel front, MatchingSlotViewModel back)
    {
        _ = AnimateWrongMatchAsync(front, back);
    }

    /// <summary>
    /// Plays a matched-pair transition as one coordinated sequence.
    /// <para>
    /// The two matched buttons sweep and fade out together. The slots refilled from
    /// the reserve (the pair opened by the previous match) stay parked on an empty,
    /// hidden presentation. Only once <b>both</b> matched fade-outs have finished are
    /// the replacement cards committed to every affected slot and faded in as one
    /// seamless batch. This keeps the fade-out of the second pair from being cut
    /// off by the refill and avoids cards popping in mid-animation.
    /// </para>
    /// </summary>
    private async Task PlayMatchedTransitionAsync(MatchingPairTransition transition)
    {
        MatchingSlotViewModel[] outgoing = [transition.Front, transition.Back];
        List<MatchingSlotViewModel> incoming = transition.RefilledSlots
            .Where(slot => !ReferenceEquals(slot, transition.Front) &&
                           !ReferenceEquals(slot, transition.Back))
            .Distinct()
            .ToList();
        List<MatchingSlotViewModel> allSlots = outgoing.Concat(incoming).Distinct().ToList();

        var owned = new Dictionary<MatchingSlotViewModel, CancellationTokenSource>();
        foreach (MatchingSlotViewModel slot in allSlots)
        {
            owned[slot] = BeginSlotAnimation(slot);
        }

        try
        {
            // The refilled slots belong to the pair matched just before this one.
            // Their previous fade-out may still be running, so take them over and
            // park them on a clean empty/hidden state until the commit phase. The
            // view model has already placed the new cards in the logical state.
            foreach (MatchingSlotViewModel slot in incoming)
            {
                slot.RestoreDisplay(hasCard: false, text: string.Empty, isSelected: false);
                if (FindSlotButton(slot) is { } refillButton)
                {
                    refillButton.ClearValue(OpacityProperty);
                    refillButton.Opacity = 0;
                }
            }

            // Phase 1: shine + slow fade-out on the matched pair, simultaneously.
            Task frontFadeOut = FadeOutMatchedSlotAsync(transition.Front, owned[transition.Front].Token);
            Task backFadeOut = FadeOutMatchedSlotAsync(transition.Back, owned[transition.Back].Token);
            await Task.WhenAll(frontFadeOut, backFadeOut);

            if (!IsCurrentSlotAnimation(transition.Front, owned[transition.Front]) ||
                !IsCurrentSlotAnimation(transition.Back, owned[transition.Back]))
            {
                // The view was unloaded or a newer transition took over.
                return;
            }

            // Phase 2: both fade-outs are done. Commit the new logical cards and
            // fade every filled slot (the matched pair's replacements plus the
            // refilled pair) in together, so the grid fills seamlessly.
            var fillTasks = new List<Task>();
            foreach (MatchingSlotViewModel slot in allSlots)
            {
                if (!owned.TryGetValue(slot, out CancellationTokenSource? cts) ||
                    !IsCurrentSlotAnimation(slot, cts))
                {
                    continue;
                }

                fillTasks.Add(CommitAndFadeInSlotAsync(slot, cts.Token));
            }

            await Task.WhenAll(fillTasks);
        }
        catch (OperationCanceledException)
        {
            // The view was unloaded or a newer transition took over a slot.
        }
        catch
        {
            // Animation failures must never leave the grid out of sync.
            foreach ((MatchingSlotViewModel slot, CancellationTokenSource cts) in owned)
            {
                if (IsCurrentSlotAnimation(slot, cts))
                {
                    slot.SyncDisplayFromLogical();
                }
            }
        }
        finally
        {
            foreach ((MatchingSlotViewModel slot, CancellationTokenSource cts) in owned)
            {
                if (IsCurrentSlotAnimation(slot, cts))
                {
                    slot.SyncDisplayFromLogical();
                    if (FindSlotButton(slot) is { } button)
                    {
                        button.ClearValue(OpacityProperty);
                    }

                    EndSlotAnimation(slot, cts);
                }
                else
                {
                    cts.Dispose();
                }
            }
        }
    }

    /// <summary>Shines a matched button and fades it out, without swapping its content yet.</summary>
    private async Task FadeOutMatchedSlotAsync(MatchingSlotViewModel slot, CancellationToken cancellationToken)
    {
        Button? button = FindSlotButton(slot);
        if (button is null)
        {
            return;
        }

        try
        {
            button.ClearValue(OpacityProperty);

            // Sweep a shine across the matched button, then fade the whole button out slowly.
            await PlayShineAsync(button, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await ViewAnimations.FadeOutAsync(button, cancellationToken: cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // A failure on one button must not block the paired fade or the refill.
        }
    }

    /// <summary>Commits the logical card to the display after fade-out and fades the slot in.</summary>
    private async Task CommitAndFadeInSlotAsync(MatchingSlotViewModel slot, CancellationToken cancellationToken)
    {
        Button? button = FindSlotButton(slot);

        // The fade-out has finished, so it is now safe to reveal the replacement card.
        slot.SyncDisplayFromLogical();

        if (button is null)
        {
            return;
        }

        try
        {
            if (slot.DisplayedHasCard)
            {
                button.ClearValue(OpacityProperty);
                button.Opacity = 0;
                await ViewAnimations.FadeInAsync(button, cancellationToken: cancellationToken);
            }
            else
            {
                // No replacement: hand opacity back to the .empty style (which hides the slot).
                button.ClearValue(OpacityProperty);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Animation failures should never block gameplay.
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
