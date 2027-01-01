using System;
using System.Collections.Generic;
using Ankilingo.Models.Accounts;

namespace Ankilingo.Models.Shopping;

public sealed class ShopFactory
{
    public const string WhiteCatSkinName = Account.StandardHelperSkin;
    public const string BlueCatSkinName = "BlueCat";
    public const string CalicoCatSkinName = "CalicoCat";
    public const string GrayCatSkinName = "GrayCat";
    public const string OrangeCatSkinName = "OrangeCat";
    public const string YellowCatSkinName = "YellowCat";
    public const string StreakFreezeName = "Streak freeze";
    public const int StreakFreezePrize = 200;
    public const string DoubleXpBoostName = "Double XP (8h)";
    public const int DoubleXpBoostPrize = 150;
    public static readonly TimeSpan DoubleXpBoostDuration = TimeSpan.FromHours(8);

    private static readonly CatalogEntry[] Catalog =
    [
        new(ItemType.HelperSkin, WhiteCatSkinName, "White Cat", 0, 1),
        new(ItemType.HelperSkin, YellowCatSkinName, "Yellow Cat", 500, 1),
        new(ItemType.HelperSkin, GrayCatSkinName, "Gray Cat", 1000, 1),
        new(ItemType.HelperSkin, OrangeCatSkinName, "Orange Cat", 2000, 1),
        new(ItemType.HelperSkin, CalicoCatSkinName, "Calico Cat", 5000, 1),
        new(ItemType.HelperSkin, BlueCatSkinName, "Blue Cat", 10000, 1),
        new(ItemType.Consumable, StreakFreezeName, "Streak Freeze", StreakFreezePrize, Account.MaxStreakFreezes),
        new(ItemType.Consumable, DoubleXpBoostName, "Double XP (8h)", DoubleXpBoostPrize, 1),
    ];

    private readonly AccountService _accountService;

    public ShopFactory(AccountService accountService)
    {
        _accountService = accountService ?? throw new ArgumentNullException(nameof(accountService));
    }

    public Shop CreateShop(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        var items = new List<ShopItem>(Catalog.Length);
        foreach (CatalogEntry entry in Catalog)
        {
            items.Add(CreateItem(account, entry));
        }

        return new Shop(account, items);
    }

    private ShopItem CreateItem(Account account, CatalogEntry entry)
    {
        return entry.ItemType switch
        {
            ItemType.HelperSkin => new ShopItem(
                entry.ItemType,
                entry.Name,
                entry.DisplayName,
                entry.Prize,
                entry.MaxOwnedCount,
                () => _accountService.GetOwnedAssetCount(account, entry.Name),
                () => _accountService.SetHelperSkin(account, entry.Name)),
            ItemType.HelperAccessory => new ShopItem(
                entry.ItemType,
                entry.Name,
                entry.DisplayName,
                entry.Prize,
                entry.MaxOwnedCount,
                () => _accountService.GetOwnedAssetCount(account, entry.Name),
                () => _accountService.SetHelperAccessory(account, entry.Name)),
            ItemType.Consumable => entry.Name == DoubleXpBoostName
                ? new ShopItem(
                    entry.ItemType,
                    entry.Name,
                    entry.DisplayName,
                    entry.Prize,
                    entry.MaxOwnedCount,
                    () => _accountService.IsDoubleXpActive(account) ? 1 : 0,
                    () => _accountService.AddDoubleXpDuration(account, DoubleXpBoostDuration))
                : new ShopItem(
                    entry.ItemType,
                    entry.Name,
                    entry.DisplayName,
                    entry.Prize,
                    entry.MaxOwnedCount,
                    () => _accountService.GetStreakFreezeCount(account),
                    () => _accountService.AddStreakFreezes(account, 1)),
            _ => throw new ArgumentOutOfRangeException(nameof(entry), entry.ItemType, "Unsupported item type."),
        };
    }

    private sealed record CatalogEntry(
        ItemType ItemType,
        string Name,
        string DisplayName,
        int Prize,
        int MaxOwnedCount);
}
