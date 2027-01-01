using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Accounts;

namespace Ankilingo.Models.Shopping;

public sealed class Shop
{
    private readonly Account _account;
    private readonly ShopItem[] _items;

    public Shop(Account account, IEnumerable<ShopItem> items)
    {
        _account = account ?? throw new ArgumentNullException(nameof(account));
        _items = items?.ToArray() ?? throw new ArgumentNullException(nameof(items));

        if (_items.Any(item => item is null))
            throw new ArgumentException("Shop items cannot contain null entries.", nameof(items));

        string? duplicateName = _items
            .GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1)
            ?.Key;
        if (duplicateName is not null)
            throw new ArgumentException($"Shop item name '{duplicateName}' is not unique.", nameof(items));
    }

    public Account Account => _account;

    public IReadOnlyList<ShopItem> Items => _items;

    /// <summary>Items that are already owned or that the account can currently afford.</summary>
    public IReadOnlyList<ShopItem> AvailableItems =>
        _items.Where(item => item.OwnedCount > 0 || _account.Coins >= item.Prize).ToArray();

    public ShopItem? FindItem(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        string trimmedName = name.Trim();
        return _items.FirstOrDefault(item =>
            string.Equals(item.Name, trimmedName, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsSelected(ShopItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.ItemType switch
        {
            ItemType.HelperSkin => string.Equals(_account.SelectedHelperSkin, item.Name, StringComparison.Ordinal),
            ItemType.HelperAccessory => string.Equals(_account.SelectedHelperAccessory, item.Name, StringComparison.Ordinal),
            _ => false,
        };
    }

    public bool CanBuy(ShopItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!_items.Contains(item)) return false;

        if (IsSelectable(item) && item.OwnedCount > 0) return true;

        return item.OwnedCount < item.MaxOwnedCount && _account.Coins >= item.Prize;
    }

    public bool Buy(string name)
    {
        ShopItem? item = FindItem(name);
        return item is not null && Buy(item);
    }

    public bool Buy(ShopItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!CanBuy(item)) return false;

        // Already-owned helper items are selected for free, while new items and
        // consumables still cost their prize.
        bool charge = !(IsSelectable(item) && item.OwnedCount > 0);
        if (charge) _account.AddCoins(-item.Prize);

        try
        {
            item.SetItem();
        }
        catch
        {
            if (charge) _account.AddCoins(item.Prize);
            throw;
        }

        return true;
    }

    private static bool IsSelectable(ShopItem item) =>
        item.ItemType is ItemType.HelperSkin or ItemType.HelperAccessory;
}
