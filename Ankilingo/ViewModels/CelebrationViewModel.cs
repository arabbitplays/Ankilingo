using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

/// <summary>
/// State for the full-window celebration overlay.
/// </summary>
public partial class CelebrationViewModel : ViewModelBase
{
    public event Action? Dismissed;

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial bool UseFlameAnimation { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    public void Show(string title, string message, bool useFlameAnimation = false)
    {
        // Reset first so a repeated celebration with the same animation restarts playback.
        if (IsVisible)
        {
            IsVisible = false;
        }

        UseFlameAnimation = useFlameAnimation;
        Title = title;
        Message = message;
        IsVisible = true;
    }

    [RelayCommand]
    public void Dismiss()
    {
        if (!IsVisible)
        {
            return;
        }

        IsVisible = false;
        Dismissed?.Invoke();
    }
}
