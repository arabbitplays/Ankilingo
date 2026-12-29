using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Ankilingo.Views;

public partial class FlameAnimationControl : UserControl
{
    private const int FrameCount = 8;
    private static readonly Bitmap[] Frames = LoadFrames();
    private readonly DispatcherTimer _timer = new()
    {
        Interval = TimeSpan.FromMilliseconds(100),
    };
    private int _frameIndex;

    public FlameAnimationControl()
    {
        InitializeComponent();
        FrameImage.Source = Frames[0];
        _timer.Tick += OnTimerTick;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private static Bitmap[] LoadFrames()
    {
        var frames = new Bitmap[FrameCount];
        for (var i = 0; i < frames.Length; i++)
        {
            var uri = new Uri(
                $"avares://Ankilingo/Assets/Animations/flame/frames/flame_{i:00}.png");
            using var stream = AssetLoader.Open(uri);
            frames[i] = new Bitmap(stream);
        }

        return frames;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _frameIndex = 0;
        FrameImage.Source = Frames[_frameIndex];
        _timer.Start();
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        _frameIndex = (_frameIndex + 1) % Frames.Length;
        FrameImage.Source = Frames[_frameIndex];
    }
}
