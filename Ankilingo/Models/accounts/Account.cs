using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.accounts;

public class Account
{
    public const int MaxStreakFreezes = 2;
    public const string StandardHelperSkin = "WhiteCat";

    public Account(
        Guid id,
        string name,
        Streak streak,
        int coins,
        int xp,
        int streakFreezes,
        IEnumerable<string>? ownedAssets = null,
        string? selectedHelperSkin = null,
        string? selectedHelperAccessory = null,
        DateTimeOffset? doubleXpUntilUtc = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Account name cannot be empty.", nameof(name));

        if (coins < 0) throw new ArgumentOutOfRangeException(nameof(coins), coins, "Coins cannot be negative.");

        if (streakFreezes < 0)
            throw new ArgumentOutOfRangeException(nameof(streakFreezes), streakFreezes,
                "Streak freezes cannot be negative.");

        if (xp < 0) throw new ArgumentOutOfRangeException(nameof(xp), xp, "XP cannot be negative.");

        Id = id;
        Name = name;
        Streak = streak ?? throw new ArgumentNullException(nameof(streak));
        Coins = coins;
        StreakFreezes = streakFreezes;
        Xp = xp;
        DoubleXpUntilUtc = doubleXpUntilUtc?.ToUniversalTime();
        OwnedAssets = (ownedAssets ?? [])
            .Where(asset => !string.IsNullOrWhiteSpace(asset))
            .Select(asset => asset.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        string fallbackSkin = OwnedAssets.Contains(StandardHelperSkin, StringComparer.Ordinal)
            ? StandardHelperSkin
            : OwnedAssets.FirstOrDefault() ?? StandardHelperSkin;
        SelectedHelperSkin = string.IsNullOrWhiteSpace(selectedHelperSkin)
            ? fallbackSkin
            : selectedHelperSkin.Trim();
        if (OwnedAssets.Count > 0 && !OwnedAssets.Contains(SelectedHelperSkin, StringComparer.Ordinal))
            SelectedHelperSkin = fallbackSkin;

        string? trimmedAccessory = string.IsNullOrWhiteSpace(selectedHelperAccessory)
            ? null
            : selectedHelperAccessory.Trim();
        SelectedHelperAccessory = trimmedAccessory is not null
            && (OwnedAssets.Count == 0 || OwnedAssets.Contains(trimmedAccessory, StringComparer.Ordinal))
                ? trimmedAccessory
                : null;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public Streak Streak { get; private set; }
    public int Coins { get; private set; }
    public int StreakFreezes { get; private set; }
    public long Xp { get; private set; }
    public DateTimeOffset? DoubleXpUntilUtc { get; private set; }
    public IReadOnlyList<string> OwnedAssets { get; private set; }
    public string SelectedHelperSkin { get; private set; }
    public string? SelectedHelperAccessory { get; private set; }

    public static Account Create(string name)
    {
        return new Account(
            Guid.NewGuid(),
            name,
            Streak.Empty,
            0,
            4000,
            MaxStreakFreezes,
            [StandardHelperSkin]);
    }

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Account name cannot be empty.", nameof(name));

        Name = name;
    }

    public void SetStreak(Streak streak)
    {
        Streak = streak ?? throw new ArgumentNullException(nameof(streak));
    }

    public void AddCoins(int amount)
    {
        var updated = (long)Coins + amount;
        if (updated is < 0 or > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Coin balance is out of range.");

        Coins = (int)updated;
    }

    public void AddXp(long amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "XP gain cannot be negative.");

        if (amount > long.MaxValue - Xp)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "XP balance overflows.");

        Xp += amount;
    }

    public bool IsDoubleXpActive(DateTimeOffset now) =>
        DoubleXpUntilUtc is { } until && until > now.ToUniversalTime();

    public TimeSpan GetRemainingDoubleXp(DateTimeOffset now)
    {
        DateTimeOffset utcNow = now.ToUniversalTime();
        return DoubleXpUntilUtc is { } until && until > utcNow ? until - utcNow : TimeSpan.Zero;
    }

    public void AddDoubleXpDuration(TimeSpan duration, DateTimeOffset now)
    {
        if (duration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Double XP duration cannot be negative.");

        if (duration == TimeSpan.Zero) return;

        DateTimeOffset utcNow = now.ToUniversalTime();
        DateTimeOffset baseTime = DoubleXpUntilUtc is { } current && current > utcNow ? current : utcNow;
        DoubleXpUntilUtc = baseTime + duration;
    }

    public void AddStreakFreezes(int amount)
    {
        var updated = (long)StreakFreezes + amount;
        if (updated < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Streak freeze count cannot be negative.");

        StreakFreezes = (int)Math.Min(updated, MaxStreakFreezes);
    }

    public bool AddOwnedAsset(string assetName)
    {
        if (string.IsNullOrWhiteSpace(assetName))
            throw new ArgumentException("Asset name cannot be empty.", nameof(assetName));

        string trimmedName = assetName.Trim();
        if (OwnedAssets.Contains(trimmedName, StringComparer.Ordinal)) return false;

        OwnedAssets = OwnedAssets.Append(trimmedName).ToArray();
        return true;
    }

    public bool SelectHelperSkin(string assetName)
    {
        if (string.IsNullOrWhiteSpace(assetName))
            throw new ArgumentException("Asset name cannot be empty.", nameof(assetName));

        string trimmedName = assetName.Trim();
        if (!OwnedAssets.Contains(trimmedName, StringComparer.Ordinal)) return false;

        SelectedHelperSkin = trimmedName;
        return true;
    }

    public bool SelectHelperAccessory(string assetName)
    {
        if (string.IsNullOrWhiteSpace(assetName))
            throw new ArgumentException("Asset name cannot be empty.", nameof(assetName));

        string trimmedName = assetName.Trim();
        if (!OwnedAssets.Contains(trimmedName, StringComparer.Ordinal)) return false;

        SelectedHelperAccessory = trimmedName;
        return true;
    }
}
