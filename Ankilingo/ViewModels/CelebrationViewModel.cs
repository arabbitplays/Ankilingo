using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

/// <summary>
/// State for the full-window Lottie celebration overlay.
/// </summary>
public partial class CelebrationViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial string AnimationPath { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    public void Show(string animationPath, string title, string message)
    {
        // Reset first so a repeated celebration with the same animation restarts playback.
        if (IsVisible)
        {
            IsVisible = false;
        }

        AnimationPath = animationPath;
        Title = title;
        Message = message;
        IsVisible = true;
    }

    [RelayCommand]
    public void Dismiss() => IsVisible = false;
}
