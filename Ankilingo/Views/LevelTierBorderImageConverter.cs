using System;
using System.Collections.Generic;
using System.Globalization;
using Ankilingo.Models.Progression;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Ankilingo.Views;

/// <summary>Converts a level integer to its cached tier border Bitmap from Assets/AccountBorders.</summary>
public sealed class LevelTierBorderImageConverter : IValueConverter
{
    private static readonly Dictionary<int, Bitmap?> Cache = [];

    public static Bitmap? LoadForLevel(int level)
    {
        int tierIndex = LevelProgression.GetTierIndex(level);
        if (Cache.TryGetValue(tierIndex, out Bitmap? cached))
        {
            return cached;
        }

        Bitmap? bitmap = null;
        try
        {
            using var stream = AssetLoader.Open(LevelTiers.GetBorderAssetUri(level));
            bitmap = new Bitmap(stream);
        }
        catch
        {
            // Keep null in design-time or missing-asset contexts.
        }

        Cache[tierIndex] = bitmap;
        return bitmap;
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        int level = value is int intLevel ? intLevel : 1;
        return LoadForLevel(level);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
