using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Ankilingo.Views;

public class SpriteAnimationControl : UserControl
{
    private static readonly Dictionary<string, Bitmap[]> FrameCache = new(StringComparer.Ordinal);
    private readonly Bitmap[] _frames;
    private readonly Image _frameImage;
    private readonly DispatcherTimer _timer;
    private readonly bool _loop;
    private readonly bool _hideWhenFinished;
    private int _frameIndex;

    protected SpriteAnimationControl(
        string framePrefix,
        int frameCount,
        int frameDurationMs,
        bool loop,
        bool hideWhenFinished = true)
    {
        _frames = GetFrames(framePrefix, frameCount);
        _loop = loop;
        _hideWhenFinished = hideWhenFinished;
        _frameImage = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
        };
        RenderOptions.SetBitmapInterpolationMode(_frameImage, BitmapInterpolationMode.None);
        RenderOptions.SetEdgeMode(_frameImage, EdgeMode.Aliased);
        Content = _frameImage;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(frameDurationMs),
        };
        _timer.Tick += OnTimerTick;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private static Bitmap[] GetFrames(string framePrefix, int frameCount)
    {
        var cacheKey = $"{framePrefix}:{frameCount}";
        if (FrameCache.TryGetValue(cacheKey, out var cachedFrames))
        {
            return cachedFrames;
        }

        var frames = new Bitmap[frameCount];
        for (var i = 0; i < frameCount; i++)
        {
            var uri = new Uri(
                $"avares://Ankilingo/Assets/Animations/{framePrefix}{i:00}.png");
            using var stream = AssetLoader.Open(uri);
            frames[i] = new Bitmap(stream);
        }

        FrameCache.Add(cacheKey, frames);
        return frames;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _frameIndex = 0;
        _frameImage.Source = _frames[_frameIndex];
        IsVisible = true;
        _timer.Start();
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (!_loop && _frameIndex == _frames.Length - 1)
        {
            _timer.Stop();
            if (_hideWhenFinished)
            {
                IsVisible = false;
            }

            return;
        }

        _frameIndex = (_frameIndex + 1) % _frames.Length;
        _frameImage.Source = _frames[_frameIndex];
    }
}

public sealed class FlameAnimationControl : SpriteAnimationControl
{
    public FlameAnimationControl() : base("flame/frames/flame_", 8, 100, loop: true)
    {
    }
}

public sealed class CelebrationAnimationControl : SpriteAnimationControl
{
    public CelebrationAnimationControl() : base("celebration/frames/celebration_", 8, 100, loop: false)
    {
    }
}

public sealed class LockAnimationControl : SpriteAnimationControl
{
    public LockAnimationControl() : base(
        "lock/frames/lock_",
        8,
        frameDurationMs: 90,
        loop: false,
        hideWhenFinished: false)
    {
    }
}
