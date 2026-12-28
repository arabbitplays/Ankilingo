using Ankilingo.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using System;

namespace Ankilingo.Views;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _menuCloseTimer = new() { Interval = TimeSpan.FromMilliseconds(140) };

    public MainWindow()
    {
        InitializeComponent();
        _menuCloseTimer.Tick += CloseMenus;
    }

    public MainWindow(MainViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    private void OnFileMenuPointerEntered(object? sender, PointerEventArgs e)
    {
        _menuCloseTimer.Stop();
        ViewMenuPopup.IsOpen = false;
        FileMenuPopup.IsOpen = true;
    }

    private void OnViewMenuPointerEntered(object? sender, PointerEventArgs e)
    {
        _menuCloseTimer.Stop();
        FileMenuPopup.IsOpen = false;
        ViewMenuPopup.IsOpen = true;
    }

    private void OnMenuPointerEntered(object? sender, PointerEventArgs e) => _menuCloseTimer.Stop();

    private void OnMenuPointerExited(object? sender, PointerEventArgs e)
    {
        _menuCloseTimer.Stop();
        _menuCloseTimer.Start();
    }

    private void CloseMenus(object? sender, EventArgs e)
    {
        _menuCloseTimer.Stop();
        FileMenuPopup.IsOpen = false;
        ViewMenuPopup.IsOpen = false;
    }
}
