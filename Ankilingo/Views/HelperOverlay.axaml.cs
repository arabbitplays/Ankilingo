using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Ankilingo.Models.helper;
using Ankilingo.Models.helper.buttons;
using Ankilingo.Services.Helper;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo.Views;

public partial class HelperOverlay : UserControl
{
    private readonly GlobalHelperState? _state;
    private readonly HelperService? _helperService;
    private Models.helper.Helper? _current;

    private Window? _hostWindow;
    private CancellationTokenSource? _animationCts;
    private Task? _animationTask;
    private const int CharDelayMs = 25;

    public HelperOverlay()
    {
        InitializeComponent();

        if (Design.IsDesignMode)
            return;

        _state = App.Services.GetRequiredService<GlobalHelperState>();
        _helperService = App.Services.GetRequiredService<HelperService>();
        _state.CurrentChanged += OnHelperShown;
        if (_state.Current is { } current)
            OnHelperShown(current);

        AttachedToVisualTree += OnAttached;
        DetachedFromVisualTree += OnDetached;

        MuteCheckBox.IsCheckedChanged += (_, _) =>
        {
            if (_current != null)
                _current.Muted = MuteCheckBox.IsChecked == true;
        };
    }

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _hostWindow = this.FindAncestorOfType<Window>();
        if (_hostWindow == null)
            return;

        _hostWindow.PropertyChanged += OnHostPropertyChanged;
        UpdateWidth();
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_state != null)
            _state.CurrentChanged -= OnHelperShown;
        if (_hostWindow != null)
            _hostWindow.PropertyChanged -= OnHostPropertyChanged;
    }

    private void OnHostPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Visual.BoundsProperty)
            UpdateWidth();
    }

    private void UpdateWidth()
    {
        if (_hostWindow == null)
            return;

        var windowWidth = _hostWindow.Bounds.Width;
        Width = windowWidth * 0.3;
        Margin = new Thickness(windowWidth * 0.2, 0, 0, 0);
    }

    private void OnHelperShown(Models.helper.Helper? helper)
    {
        if (_current != null)
            _current.StateChanged -= Render;

        _current = helper;

        if (helper == null)
        {
            IsVisible = false;
            return;
        }

        helper.StateChanged += Render;
        Render();
        IsVisible = true;
    }

    private void Render()
    {
        if (_current == null)
            return;

        var state = _current.CurrentState;

        AnimateText(state.Text);

        var spritePath = _helperService?.CurrentSpriteSet.GetSpritePath(state.Sprite);
        SpriteImage.Source = spritePath is not null && File.Exists(spritePath) ? new Bitmap(spritePath) : null;

        MuteCheckBox.IsVisible = _current.CanBeMuted;
        MuteCheckBox.IsChecked = _current.Muted;

        ButtonPanel.Children.Clear();
        foreach (var button in state.Buttons)
        {
            var btn = new Button { Content = button.Text, Margin = new Thickness(0, 0, 6, 6) };
            btn.Click += (_, _) =>
            {
                button.Click();
                if (button.Type == ButtonType.CLOSE_WINDOW)
                    _hostWindow?.Close();
            };
            ButtonPanel.Children.Add(btn);
        }
    }

    private async void AnimateText(string text)
    {
        _animationCts?.Cancel();
        var previous = _animationTask;
        if (previous != null)
        {
            try { await previous; }
            catch { }
        }

        var cts = new CancellationTokenSource();
        _animationCts = cts;

        _animationTask = Task.Run(async () =>
        {
            await Dispatcher.UIThread.InvokeAsync(() => TextBlock.Text = string.Empty);
            try
            {
                foreach (char c in text)
                {
                    cts.Token.ThrowIfCancellationRequested();
                    await Dispatcher.UIThread.InvokeAsync(() => TextBlock.Text += c);
                    await Task.Delay(CharDelayMs, cts.Token);
                }
            }
            catch (OperationCanceledException) { }
        }, cts.Token);
    }
}
