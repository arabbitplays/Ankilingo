using System;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Progression;

namespace Ankilingo.ViewModels;

/// <summary>
///     Shows what the player earned: a celebration for a finished session or daily goal, then a
///     level-up for the levels gained in the meantime once the celebration is dismissed.
/// </summary>
public sealed class RewardPresenter
{
    private XpAwardResult? _lastSessionXp;
    private XpAwardResult? _pendingLevelUp;

    public RewardPresenter(EventMessageQueue? eventQueue)
    {
        eventQueue?.Subscribe<XpGained>(OnXpGained);
        Celebration.Dismissed += PresentPendingLevelUp;
        LevelUp.Dismissed += () => LevelUpDismissed?.Invoke();
    }

    public CelebrationViewModel Celebration { get; } = new();

    public LevelUpViewModel LevelUp { get; } = new();

    /// <summary>Raised with the account's level whenever gained XP changes it.</summary>
    public event Action<int>? LevelChanged;

    public event Action? LevelUpDismissed;

    /// <summary>Dismisses the overlay on top, if any. Returns whether one was open.</summary>
    public bool DismissOverlay()
    {
        if (LevelUp.IsVisible)
        {
            LevelUp.Dismiss();
            return true;
        }

        if (Celebration.IsVisible)
        {
            Celebration.Dismiss();
            return true;
        }

        return false;
    }

    public void ShowCelebration(string title, string message) => Show(title, message, 0, null, useFlameAnimation: false);

    /// <summary>Celebrates a finished session with its coins and the XP it granted.</summary>
    public void ShowSessionCelebration(string title, string message, int coinReward) =>
        Show(title, message, coinReward, ConsumeSessionXp(), useFlameAnimation: false);

    /// <summary>Celebrates a reached daily goal, including the session reward when one was granted.</summary>
    public void ShowStreakCelebration(string title, string message, int sessionRewardCoins) =>
        Show(
            title,
            message,
            sessionRewardCoins,
            sessionRewardCoins > 0 ? ConsumeSessionXp() : null,
            useFlameAnimation: true);

    /// <summary>Shows a pending level-up now, unless a celebration will show it when dismissed.</summary>
    public void PresentLevelUpUnlessCelebrating()
    {
        if (!Celebration.IsVisible)
            PresentPendingLevelUp();
    }

    private void Show(string title, string message, int coinReward, XpAwardResult? xpReward, bool useFlameAnimation)
    {
        Celebration.Show(
            title,
            message,
            useFlameAnimation: useFlameAnimation,
            coinReward: coinReward,
            xpReward: xpReward?.DisplayBaseXp ?? 0,
            isDoubleXp: xpReward?.IsDoubleXp ?? false);
    }

    private XpAwardResult? ConsumeSessionXp()
    {
        if (_lastSessionXp is not { } xp)
            return null;

        _lastSessionXp = null;
        return xp.XpGained > 0 ? xp : null;
    }

    private void OnXpGained(XpGained gained)
    {
        var result = new XpAwardResult(
            gained.Coins,
            gained.XpAmount,
            gained.PreviousXp,
            gained.NewXp,
            gained.BaseXp,
            gained.IsDoubleXp,
            gained.DoubleXpHoursAdded);
        _lastSessionXp = result;
        LevelChanged?.Invoke(result.NewLevel);
        if (result.LevelsGained > 0)
            _pendingLevelUp = _pendingLevelUp is null ? result : Combine(_pendingLevelUp, result);
    }

    private void PresentPendingLevelUp()
    {
        if (_pendingLevelUp is not { } reward)
            return;

        _pendingLevelUp = null;
        LevelChanged?.Invoke(reward.NewLevel);
        LevelUp.Show(reward);
    }

    private static XpAwardResult Combine(XpAwardResult earlier, XpAwardResult later) => new(
        earlier.Coins + later.Coins,
        earlier.XpGained + later.XpGained,
        earlier.PreviousXp,
        later.NewXp,
        earlier.DisplayBaseXp + later.DisplayBaseXp,
        earlier.IsDoubleXp || later.IsDoubleXp,
        earlier.DoubleXpHoursAdded + later.DoubleXpHoursAdded);
}
