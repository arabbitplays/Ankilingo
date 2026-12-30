using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace Ankilingo.Views;

public partial class DeckMainView : UserControl
{
    public DeckMainView()
    {
        InitializeComponent();
    }
}

/// <summary>Converts a tree depth (0, 1, 2, …) into a left indentation margin.</summary>
public sealed class DepthToIndentConverter : IValueConverter
{
    public double IndentWidth { get; set; } = 18;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        int depth = value is int d ? d : 0;
        return new Thickness(depth * IndentWidth, 0, 0, 0);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
