using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Styling;

namespace Ankilingo.Views;

internal static class ViewAnimations
{
    public static readonly TimeSpan FastFadeInDuration = TimeSpan.FromMilliseconds(140);
    public static readonly TimeSpan SlowFadeOutDuration = TimeSpan.FromMilliseconds(480);
    public static readonly TimeSpan ShineDuration = TimeSpan.FromMilliseconds(450);

    public static Animation CreateOpacityAnimation(
        double from,
        double to,
        TimeSpan duration,
        Easing? easing = null)
    {
        return new Animation
        {
            Duration = duration,
            FillMode = FillMode.Forward,
            Easing = easing ?? new LinearEasing(),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0d),
                    Setters = { new Setter(Visual.OpacityProperty, from) }
                },
                new KeyFrame
                {
                    Cue = new Cue(1d),
                    Setters = { new Setter(Visual.OpacityProperty, to) }
                }
            }
        };
    }

    public static async Task FadeInAsync(
        Visual visual,
        TimeSpan? duration = null,
        CancellationToken cancellationToken = default)
    {
        visual.Opacity = 0;
        Animation animation = CreateOpacityAnimation(
            0,
            1,
            duration ?? FastFadeInDuration,
            new CubicEaseOut());
        await animation.RunAsync(visual, cancellationToken);
        visual.Opacity = 1;
    }

    public static async Task FadeOutAsync(
        Visual visual,
        TimeSpan? duration = null,
        CancellationToken cancellationToken = default)
    {
        Animation animation = CreateOpacityAnimation(
            1,
            0,
            duration ?? SlowFadeOutDuration,
            new CubicEaseIn());
        await animation.RunAsync(visual, cancellationToken);
        visual.Opacity = 0;
    }
}
