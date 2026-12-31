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

    [ObservableProperty]
    public partial string Description { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasCoinReward { get; private set; }

    [ObservableProperty]
    public partial string CoinRewardText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasXpReward { get; private set; }

    [ObservableProperty]
    public partial string XpRewardText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsDoubleXp { get; private set; }

    [ObservableProperty]
    public partial bool HasRewards { get; private set; }

    public void Show(
        string title,
        string message,
        bool useFlameAnimation = false,
        int coinReward = 0,
        long xpReward = 0,
        bool isDoubleXp = false)
    {
        // Reset first so a repeated celebration with the same animation restarts playback.
        if (IsVisible)
        {
            IsVisible = false;
        }

        UseFlameAnimation = useFlameAnimation;
        Title = title;
        Description = message;
        HasCoinReward = coinReward > 0;
        CoinRewardText = coinReward > 0 ? $"+{coinReward}" : string.Empty;
        HasXpReward = xpReward > 0;
        XpRewardText = xpReward > 0 ? $"+{xpReward}" : string.Empty;
        IsDoubleXp = xpReward > 0 && isDoubleXp;
        HasRewards = HasCoinReward || HasXpReward;

        // Keep the plain-text summary for callers/tests that inspect the message directly.
        string legacyMessage = message;
        if (coinReward > 0)
        {
            legacyMessage += $"\n+{coinReward} Marx";
        }

        if (xpReward > 0)
        {
            legacyMessage += isDoubleXp ? $"\n+{xpReward} XP  x2" : $"\n+{xpReward} XP";
        }

        Message = legacyMessage;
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
