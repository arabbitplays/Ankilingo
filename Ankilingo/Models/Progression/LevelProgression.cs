using System;

namespace Ankilingo.Models.Progression;

public readonly record struct LevelProgress(
    int Level,
    long XpIntoLevel,
    long XpForNextLevel,
    double Fraction);

/// <summary>Pure XP, level curve, and tier math.</summary>
public static class LevelProgression
{
    public const int BaseLevelXp = 100;
    public const double LevelExponent = 1.6;
    public const int TierCount = 20;
    public static readonly TimeSpan LevelUpDoubleXpBonus = TimeSpan.FromHours(2);

    /// <summary>Cumulative XP required to reach <paramref name="level"/>: round(100 * (level - 1)^1.6).</summary>
    public static long TotalXpForLevel(int level)
    {
        if (level < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Level must be at least 1.");
        }

        if (level == 1)
        {
            return 0;
        }

        return (long)Math.Round(BaseLevelXp * Math.Pow(level - 1, LevelExponent), MidpointRounding.AwayFromZero);
    }

    /// <summary>XP required to advance from <paramref name="level"/> to <paramref name="level"/> + 1.</summary>
    public static long NeedForLevel(int level)
    {
        if (level < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Level must be at least 1.");
        }

        return TotalXpForLevel(level + 1) - TotalXpForLevel(level);
    }

    /// <summary>Largest level L such that TotalXpForLevel(L) &lt;= xp.</summary>
    public static int GetLevel(long xp)
    {
        if (xp <= 0)
        {
            return 1;
        }

        int level = Math.Max(1, (int)Math.Floor(1d + Math.Pow((double)xp / BaseLevelXp, 1d / LevelExponent)));

        while (TotalXpForLevel(level + 1) <= xp)
        {
            level++;
        }

        while (level > 1 && TotalXpForLevel(level) > xp)
        {
            level--;
        }

        return level;
    }

    /// <summary>Returns the current level, XP within that level, requirement, and [0..1] progress fraction.</summary>
    public static LevelProgress GetProgress(long xp)
    {
        long clamped = xp < 0 ? 0 : xp;
        int level = GetLevel(clamped);
        long levelStart = TotalXpForLevel(level);
        long need = NeedForLevel(level);
        long into = clamped - levelStart;
        double fraction = need <= 0 ? 0d : Math.Clamp((double)into / need, 0d, 1d);
        return new LevelProgress(level, into, need, fraction);
    }

    /// <summary>Returns the zero-based border tier index (0..19), one tier per 10 levels: 1-10, 11-20, ...</summary>
    public static int GetTierIndex(int level) => Math.Clamp((level - 1) / 10, 0, TierCount - 1);

    /// <summary>Formats a remaining double-XP boost duration concisely for UI badges.</summary>
    public static string FormatBoostRemaining(TimeSpan remaining)
    {
        if (remaining <= TimeSpan.Zero)
        {
            return string.Empty;
        }

        if (remaining.TotalHours >= 1)
        {
            int hours = (int)Math.Floor(remaining.TotalHours);
            int minutes = remaining.Minutes;
            return minutes > 0 ? $"{hours}h {minutes}m" : $"{hours}h";
        }

        if (remaining.TotalMinutes >= 1)
        {
            return $"{(int)Math.Ceiling(remaining.TotalMinutes)}m";
        }

        return "< 1m";
    }
}