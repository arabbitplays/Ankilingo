using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Ankilingo.Views;

/// <summary>
/// Draws the 32x32 dormant border as a 9-slice: 8px corners and a 16px stretchable middle.
/// </summary>
public class NinePatchBorder : Decorator
{
    public const string DormantBorderSource = "avares://Ankilingo/Assets/Borders/dormant_border.png";

    public static readonly StyledProperty<string?> SourceProperty =
        AvaloniaProperty.Register<NinePatchBorder, string?>(nameof(Source), DormantBorderSource);

    public static readonly StyledProperty<int> CornerSizeProperty =
        AvaloniaProperty.Register<NinePatchBorder, int>(nameof(CornerSize), 8);

    public static readonly StyledProperty<IBrush?> OverlayBrushProperty =
        AvaloniaProperty.Register<NinePatchBorder, IBrush?>(nameof(OverlayBrush));

    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public int CornerSize
    {
        get => GetValue(CornerSizeProperty);
        set => SetValue(CornerSizeProperty, value);
    }

    public IBrush? OverlayBrush
    {
        get => GetValue(OverlayBrushProperty);
        set => SetValue(OverlayBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var bitmap = NinePatchBitmapCache.Get(Source);
        if (bitmap is not null)
        {
            using (context.PushRenderOptions(new RenderOptions
                   {
                       BitmapInterpolationMode = BitmapInterpolationMode.None,
                       EdgeMode = EdgeMode.Aliased,
                   }))
            {
                NinePatchRenderer.Draw(context, bitmap, bounds, CornerSize);
            }
        }

        if (OverlayBrush is not null)
        {
            context.DrawRectangle(OverlayBrush, null, new RoundedRect(bounds, 2));
        }

        base.Render(context);
    }
}

/// <summary>
/// Button that renders the dormant 9-slice border behind its content.
/// </summary>
public class NinePatchButton : Button
{
    public static readonly StyledProperty<string?> SourceProperty =
        AvaloniaProperty.Register<NinePatchButton, string?>(nameof(Source), NinePatchBorder.DormantBorderSource);

    public static readonly StyledProperty<int> CornerSizeProperty =
        AvaloniaProperty.Register<NinePatchButton, int>(nameof(CornerSize), 8);

    public static readonly StyledProperty<bool> IsSelectedProperty =
        AvaloniaProperty.Register<NinePatchButton, bool>(nameof(IsSelected));

    private static readonly IBrush SelectedOverlay = new SolidColorBrush(Color.FromArgb(96, 47, 128, 237));
    private static readonly IBrush HoverOverlay = new SolidColorBrush(Color.FromArgb(22, 255, 255, 255));

    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public int CornerSize
    {
        get => GetValue(CornerSizeProperty);
        set => SetValue(CornerSizeProperty, value);
    }

    public bool IsSelected
    {
        get => GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        if (bounds.Width > 0 && bounds.Height > 0)
        {
            var bitmap = NinePatchBitmapCache.Get(Source);
            if (bitmap is not null)
            {
                using (context.PushRenderOptions(new RenderOptions
                       {
                           BitmapInterpolationMode = BitmapInterpolationMode.None,
                           EdgeMode = EdgeMode.Aliased,
                       }))
                {
                    NinePatchRenderer.Draw(context, bitmap, bounds, CornerSize);
                }
            }

            var overlay = IsSelected
                ? SelectedOverlay
                : IsPointerOver && IsEffectivelyEnabled ? HoverOverlay : null;
            if (overlay is not null)
            {
                context.DrawRectangle(overlay, null, new RoundedRect(bounds, 2));
            }
        }

        base.Render(context);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsSelectedProperty ||
            change.Property == IsPointerOverProperty ||
            change.Property == IsEnabledProperty)
        {
            InvalidateVisual();
        }
    }
}

internal static class NinePatchBitmapCache
{
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.Ordinal);

    public static Bitmap? Get(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return null;
        }

        if (Cache.TryGetValue(source, out var cached))
        {
            return cached;
        }

        Bitmap? bitmap = null;
        try
        {
            using var stream = AssetLoader.Open(new Uri(source));
            bitmap = new Bitmap(stream);
        }
        catch
        {
            // Leave the border invisible if the asset is missing.
        }

        Cache[source] = bitmap;
        return bitmap;
    }
}

internal static class NinePatchRenderer
{
    public static void Draw(DrawingContext context, Bitmap bitmap, Rect bounds, int cornerSize)
    {
        var sourceWidth = bitmap.PixelSize.Width;
        var sourceHeight = bitmap.PixelSize.Height;
        var corner = Math.Clamp(cornerSize, 0, Math.Min(sourceWidth, sourceHeight) / 2);
        if (corner == 0)
        {
            context.DrawImage(bitmap, new Rect(0, 0, sourceWidth, sourceHeight), bounds);
            return;
        }

        var middleSourceWidth = sourceWidth - corner * 2;
        var middleSourceHeight = sourceHeight - corner * 2;
        var middleDestWidth = bounds.Width - corner * 2;
        var middleDestHeight = bounds.Height - corner * 2;

        // Keep every slice at its source pixel size. Edges and the center repeat
        // their source pixels to fill larger controls without distorting the art.
        var sourceColumns = new (double Start, double Size)[]
        {
            (0, corner),
            (corner, middleSourceWidth),
            (sourceWidth - corner, corner),
        };
        var sourceRows = new (double Start, double Size)[]
        {
            (0, corner),
            (corner, middleSourceHeight),
            (sourceHeight - corner, corner),
        };
        var destColumns = new (double Start, double Size)[]
        {
            (0, corner),
            (corner, middleDestWidth),
            (bounds.Width - corner, corner),
        };
        var destRows = new (double Start, double Size)[]
        {
            (0, corner),
            (corner, middleDestHeight),
            (bounds.Height - corner, corner),
        };

        for (var row = 0; row < 3; row++)
        {
            if (sourceRows[row].Size <= 0 || destRows[row].Size <= 0)
            {
                continue;
            }

            for (var column = 0; column < 3; column++)
            {
                if (sourceColumns[column].Size <= 0 || destColumns[column].Size <= 0)
                {
                    continue;
                }

                var sourceRect = new Rect(
                    sourceColumns[column].Start,
                    sourceRows[row].Start,
                    sourceColumns[column].Size,
                    sourceRows[row].Size);
                var destRect = new Rect(
                    bounds.X + destColumns[column].Start,
                    bounds.Y + destRows[row].Start,
                    destColumns[column].Size,
                    destRows[row].Size);

                DrawTiled(
                    context,
                    bitmap,
                    sourceRect,
                    destRect,
                    tileHorizontally: column == 1,
                    tileVertically: row == 1);
            }
        }
    }

    private static void DrawTiled(
        DrawingContext context,
        Bitmap bitmap,
        Rect source,
        Rect destination,
        bool tileHorizontally,
        bool tileVertically)
    {
        var tileWidth = tileHorizontally ? source.Width : destination.Width;
        var tileHeight = tileVertically ? source.Height : destination.Height;
        if (tileWidth <= 0 || tileHeight <= 0)
        {
            return;
        }

        for (var y = 0.0; y < destination.Height; y += tileHeight)
        {
            var height = Math.Min(tileHeight, destination.Height - y);
            for (var x = 0.0; x < destination.Width; x += tileWidth)
            {
                var width = Math.Min(tileWidth, destination.Width - x);
                var sourceWidth = tileHorizontally ? width : source.Width;
                var sourceHeight = tileVertically ? height : source.Height;
                var sourceRect = new Rect(source.X, source.Y, sourceWidth, sourceHeight);
                var destRect = new Rect(
                    destination.X + x,
                    destination.Y + y,
                    width,
                    height);
                context.DrawImage(bitmap, sourceRect, destRect);
            }
        }
    }
}
