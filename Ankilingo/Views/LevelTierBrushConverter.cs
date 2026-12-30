using System;
using System.Globalization;
using Ankilingo.Models.progression;
using Avalonia.Data.Converters;

namespace Ankilingo.Views;

/// <summary>Converts a level integer to its tier SolidColorBrush.</summary>
public sealed class LevelTierBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        int level = value is int intLevel ? intLevel : 1;
        return LevelTiers.GetBrush(level);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
