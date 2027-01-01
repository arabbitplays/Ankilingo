using System;

namespace Ankilingo.Models.Shopping;

public sealed class ShopItem
{
    public ShopItem(
        ItemType itemType,
        string name,
        string displayName,
        int prize,
        int maxOwnedCount,
        Func<int> getOwnedCount,
        Action setItem)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Shop item name cannot be empty.", nameof(name));

        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Shop item display name cannot be empty.", nameof(displayName));

        if (prize < 0)
            throw new ArgumentOutOfRangeException(nameof(prize), prize, "Prize cannot be negative.");

        if (maxOwnedCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxOwnedCount), maxOwnedCount, "Max owned count must be positive.");

        ItemType = itemType;
        Name = name.Trim();
        DisplayName = displayName.Trim();
        Prize = prize;
        MaxOwnedCount = maxOwnedCount;
        GetOwnedCount = getOwnedCount ?? throw new ArgumentNullException(nameof(getOwnedCount));
        SetItem = setItem ?? throw new ArgumentNullException(nameof(setItem));
    }

    public ItemType ItemType { get; }
    public string Name { get; }
    public string DisplayName { get; }
    public int Prize { get; }
    public int MaxOwnedCount { get; }
    public Func<int> GetOwnedCount { get; }
    public Action SetItem { get; }

    public int OwnedCount => GetOwnedCount();
}
