using System;

namespace Ankilingo.Models.accounts;

/// <summary>Snapshot of an account used by the account overview.</summary>
public sealed record AccountInfo(
    Guid AccountId,
    string Name,
    Streak Streak,
    int Coins,
    int StreakFreezes,
    DateOnly Today,
    long Xp = 0,
    DateTimeOffset? DoubleXpUntilUtc = null)
{
    public int StreakLength => Streak.Length;
}