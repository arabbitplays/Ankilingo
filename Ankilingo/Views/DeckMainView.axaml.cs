using System;
using System.Globalization;
using Ankilingo.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;

namespace Ankilingo.Views;

public partial class DeckMainView : UserControl
{
    private DeckTreeRowViewModel? _menuRow;

    public DeckMainView()
    {
        InitializeComponent();
    }

    private void OnDeckMenuClick(object? sender, RoutedEventArgs e)
    {
        _menuRow = (sender as Control)?.DataContext as DeckTreeRowViewModel;
    }

    private void OnEditDeckClick(object? sender, RoutedEventArgs e)
    {
        if (_menuRow is not { } row)
            return;

        _menuRow = null;
        row.EditDeckCommand.Execute(null);
    }

    private void OnDeleteDeckClick(object? sender, RoutedEventArgs e)
    {
        if (_menuRow is not { } row)
            return;

        _menuRow = null;
        row.DeleteDeckCommand.Execute(null);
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
