using System;

namespace Ankilingo.Models.accounts;

public class Account
{
    public const int MaxStreakFreezes = 2;

    public Account(Guid id, string name, Streak streak, int coins, int streakFreezes)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Account name cannot be empty.", nameof(name));
        }

        if (coins < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(coins), coins, "Coins cannot be negative.");
        }

        if (streakFreezes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(streakFreezes), streakFreezes, "Streak freezes cannot be negative.");
        }

        Id = id;
        Name = name;
        Streak = streak ?? throw new ArgumentNullException(nameof(streak));
        Coins = coins;
        StreakFreezes = streakFreezes;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public Streak Streak { get; private set; }
    public int Coins { get; private set; }
    public int StreakFreezes { get; private set; }

    public static Account Create(string name) => new(Guid.NewGuid(), name, Streak.Empty, 0, 0);

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Account name cannot be empty.", nameof(name));
        }

        Name = name;
    }

    public void SetStreak(Streak streak) => Streak = streak ?? throw new ArgumentNullException(nameof(streak));

    public void AddCoins(int amount)
    {
        long updated = (long)Coins + amount;
        if (updated is < 0 or > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Coin balance is out of range.");
        }

        Coins = (int)updated;
    }

    public void AddStreakFreezes(int amount)
    {
        long updated = (long)StreakFreezes + amount;
        if (updated < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Streak freeze count cannot be negative.");
        }

        StreakFreezes = (int)Math.Min(updated, MaxStreakFreezes);
    }
}
