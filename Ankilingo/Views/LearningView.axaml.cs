using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Ankilingo.ViewModels;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Ankilingo.Views;

public partial class LearningView : UserControl
{
    private LearningViewModel? _viewModel;

    public LearningView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as LearningViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnFinishedStandardButtonPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is LearningViewModel viewModel)
        {
            viewModel.ShowSessionFinishedMessageCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LearningViewModel.IsUnlockPopupOpen) && _viewModel?.IsUnlockPopupOpen == true)
        {
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    // Wait for popup to be laid out/visible before animating.
                    await Task.Delay(50);
                    await PlayLockDestroyedAnimation();
                }
                catch
                {
                    // Animation failures should not break session creation.
                }
            }, DispatcherPriority.Loaded);
        }
    }

    public async Task PlayLockDestroyedAnimation()
    {
        if (LockIcon.RenderTransform is not TransformGroup lockGroup ||
            lockGroup.Children.Count < 2 ||
            lockGroup.Children[0] is not ScaleTransform scale ||
            lockGroup.Children[1] is not RotateTransform rotate)
        {
            return;
        }

        Shards.IsVisible = true;
        Shards.Opacity = 1;
        LockIcon.Opacity = 1;
        scale.ScaleX = 1;
        scale.ScaleY = 1;
        rotate.Angle = 0;
        ResetShard(Shard1);
        ResetShard(Shard2);
        ResetShard(Shard3);
        ResetShard(Shard4);

        var duration = TimeSpan.FromMilliseconds(700);
        var easing = new CubicEaseOut();

        var scaleAnim = new Animation
        {
            Duration = duration,
            FillMode = FillMode.Forward,
            Easing = easing,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1d), new Setter(ScaleTransform.ScaleYProperty, 1d) } },
                new KeyFrame { Cue = new Cue(0.2d), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.15d), new Setter(ScaleTransform.ScaleYProperty, 1.15d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(ScaleTransform.ScaleXProperty, 0.25d), new Setter(ScaleTransform.ScaleYProperty, 0.25d) } }
            }
        };

        var rotateAnim = new Animation
        {
            Duration = duration,
            FillMode = FillMode.Forward,
            Easing = easing,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(RotateTransform.AngleProperty, 0d) } },
                new KeyFrame { Cue = new Cue(0.2d), Setters = { new Setter(RotateTransform.AngleProperty, -10d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(RotateTransform.AngleProperty, 24d) } }
            }
        };

        var fadeAnim = new Animation
        {
            Duration = duration,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 1d) } },
                new KeyFrame { Cue = new Cue(0.3d), Setters = { new Setter(OpacityProperty, 1d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 0d) } }
            }
        };

        await Task.WhenAll(
            scaleAnim.RunAsync(scale),
            rotateAnim.RunAsync(rotate),
            fadeAnim.RunAsync(LockIcon),
            AnimateShards(duration));
    }

    private static void ResetShard(TextBlock shard)
    {
        shard.Opacity = 1;
        if (shard.RenderTransform is not TransformGroup group)
        {
            return;
        }

        foreach (var t in group.Children)
        {
            if (t is TranslateTransform tr) { tr.X = 0; tr.Y = 0; }
            if (t is RotateTransform r) { r.Angle = 0; }
        }
    }

    private async Task AnimateShards(TimeSpan duration)
    {
        await Task.WhenAll(
            AnimateShard(Shard1, -35, -45, -120, duration),
            AnimateShard(Shard2, 40, -35, 140, duration),
            AnimateShard(Shard3, -20, 45, -80, duration),
            AnimateShard(Shard4, 45, 40, 100, duration));
    }

    private static Task AnimateShard(TextBlock shard, double x, double y, double angle, TimeSpan duration)
    {
        if (shard.RenderTransform is not TransformGroup group ||
            group.Children.Count < 2 ||
            group.Children[0] is not RotateTransform rotate ||
            group.Children[1] is not TranslateTransform translate)
        {
            return Task.CompletedTask;
        }

        var translateAnim = new Animation
        {
            Duration = duration,
            FillMode = FillMode.Forward,
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(TranslateTransform.XProperty, 0d), new Setter(TranslateTransform.YProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(TranslateTransform.XProperty, x), new Setter(TranslateTransform.YProperty, y) } }
            }
        };

        var rotateAnim = new Animation
        {
            Duration = duration,
            FillMode = FillMode.Forward,
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(RotateTransform.AngleProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(RotateTransform.AngleProperty, angle) } }
            }
        };

        var fadeAnim = new Animation
        {
            Duration = duration,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 1d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 0d) } }
            }
        };

        return Task.WhenAll(translateAnim.RunAsync(translate), rotateAnim.RunAsync(rotate), fadeAnim.RunAsync(shard));
    }
}

