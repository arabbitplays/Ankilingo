using System;
using Ankilingo.Models.accounts;

namespace Ankilingo.Models.session;

/// <summary>Centralizes account rewards granted by game modes.</summary>
public sealed class SessionRewardService
{
    public const int StandardSessionCompletionCoins = 100;
    public const int HardModeSessionCompletionCoins = 20;

    private readonly AccountService _accountService;

    public SessionRewardService(AccountService accountService)
    {
        _accountService = accountService ?? throw new ArgumentNullException(nameof(accountService));
    }

    /// <summary>Awards the standard session completion reward, or zero if no account exists.</summary>
    public int AwardStandardSessionCompletion()
    {
        return Award(StandardSessionCompletionCoins);
    }

    /// <summary>Awards matching session coins based on pairs matched and longest streak.</summary>
    public int AwardMatchingPairs(int matchedPairs, int longestStreak)
    {
        if (matchedPairs < 0)
            throw new ArgumentOutOfRangeException(nameof(matchedPairs), matchedPairs, "Matched pairs cannot be negative.");
        if (longestStreak < 0)
            throw new ArgumentOutOfRangeException(nameof(longestStreak), longestStreak, "Longest streak cannot be negative.");

        return Award(checked(matchedPairs / 4 + longestStreak));
    }

    /// <summary>Awards the hard mode completion reward, or zero if no account exists.</summary>
    public int AwardHardModeSessionCompletion() => Award(HardModeSessionCompletionCoins);

    private int Award(int coins)
    {
        Account? account = _accountService.GetAccount();
        if (account is null)
        {
            return 0;
        }

        _accountService.AddCoins(account, coins);
        return coins;
    }
}
