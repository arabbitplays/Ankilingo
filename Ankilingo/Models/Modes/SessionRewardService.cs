using System;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Progression;

namespace Ankilingo.Models.Modes;

/// <summary>Centralizes account rewards granted by game modes.</summary>
public sealed class SessionRewardService
{
    public const int StandardSessionCompletionCoins = 100;
    public const int HardModeSessionCompletionCoins = 20;

    public const long StandardSessionCompletionXp = 180;
    public const long HardModeSessionCompletionXp = 70;

    private readonly AccountService _accountService;
    private readonly EventMessageQueue _events;

    public SessionRewardService(AccountService accountService, EventMessageQueue events)
    {
        _accountService = accountService ?? throw new ArgumentNullException(nameof(accountService));
        _events = events ?? throw new ArgumentNullException(nameof(events));
    }

    /// <summary>Awards the standard session completion reward, or zero if no account exists.</summary>
    public int AwardStandardSessionCompletion()
    {
        return Award(StandardSessionCompletionCoins, StandardSessionCompletionXp);
    }

    /// <summary>Awards matching session coins and XP based on pairs matched and longest streak.</summary>
    public int AwardMatchingPairs(int matchedPairs, int longestStreak)
    {
        if (matchedPairs < 0)
            throw new ArgumentOutOfRangeException(nameof(matchedPairs), matchedPairs, "Matched pairs cannot be negative.");
        if (longestStreak < 0)
            throw new ArgumentOutOfRangeException(nameof(longestStreak), longestStreak, "Longest streak cannot be negative.");

        int coins = checked(matchedPairs / 4 + longestStreak);
        long baseXp = checked(matchedPairs / 2 + longestStreak);
        return Award(coins, baseXp);
    }

    /// <summary>Awards the hard mode completion reward, or zero if no account exists.</summary>
    public int AwardHardModeSessionCompletion() => Award(HardModeSessionCompletionCoins, HardModeSessionCompletionXp);

    private int Award(int coins, long baseXp)
    {
        Account? account = _accountService.GetAccount();
        if (account is null)
        {
            return 0;
        }

        bool isDoubleXp = _accountService.IsDoubleXpActive(account);
        long xpGranted = isDoubleXp ? checked(baseXp * 2) : baseXp;
        long previousXp = account.Xp;
        int previousLevel = LevelProgression.GetLevel(previousXp);
        int newLevel = LevelProgression.GetLevel(previousXp + xpGranted);
        int levelsGained = Math.Max(0, newLevel - previousLevel);
        TimeSpan doubleXpBonus = levelsGained > 0
            ? LevelProgression.LevelUpDoubleXpBonus * levelsGained
            : TimeSpan.Zero;
        int bonusHours = (int)doubleXpBonus.TotalHours;

        _accountService.AddSessionReward(account, coins, xpGranted, doubleXpBonus);
        _events.Publish(new XpGained(coins, xpGranted, previousXp, account.Xp, baseXp, isDoubleXp, bonusHours));
        return coins;
    }
}
