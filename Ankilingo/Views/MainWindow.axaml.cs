using Ankilingo.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System;

namespace Ankilingo.Views;

public partial class MainWindow : Window
{
    // Popup pointer events arrive after the trigger's exit event on Windows.
    // Leave enough time for the pointer to cross into Avalonia's popup window.
    private readonly DispatcherTimer _menuCloseTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public MainWindow()
    {
        InitializeComponent();
        _menuCloseTimer.Tick += CloseMenus;
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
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
        if (IsPointerOverMenuRegion())
            return;

        FileMenuPopup.IsOpen = false;
        ViewMenuPopup.IsOpen = false;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        if (FileMenuPopup.IsOpen || ViewMenuPopup.IsOpen)
        {
            _menuCloseTimer.Stop();
            FileMenuPopup.IsOpen = false;
            ViewMenuPopup.IsOpen = false;
            e.Handled = true;
            return;
        }

        if (DataContext is MainViewModel viewModel && viewModel.HandleEscape())
        {
            e.Handled = true;
        }
    }

    private bool IsPointerOverMenuRegion() =>
        FileMenuButton.IsPointerOver ||
        ViewMenuButton.IsPointerOver ||
        FileMenuPopup.Child?.IsPointerOver == true ||
        ViewMenuPopup.Child?.IsPointerOver == true;
}
