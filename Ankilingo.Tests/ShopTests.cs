using System.Linq;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Shopping;

namespace Ankilingo.Tests;

public class ShopTests
{
    private const int BlueCatPrize = 10000;

    private static Account CreateAccountWithNoFreezes(AccountService accountService)
    {
        Account account = accountService.GetAccount()!;
        account.AddStreakFreezes(-account.StreakFreezes);
        accountService.SaveAccount(account);
        return account;
    }

    [Test]
    public void CreateShop_WiresCatalogAndAccountCounts()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores);
        Account account = CreateAccountWithNoFreezes(accountService);
        var factory = new ShopFactory(accountService);

        Shop shop = factory.CreateShop(account);

        Assert.That(shop.Items, Has.Count.EqualTo(8));
        ShopItem white = shop.Items.Single(item => item.Name == "WhiteCat");
        Assert.That(white.DisplayName, Is.EqualTo("White Cat"));
        Assert.That(white.OwnedCount, Is.EqualTo(1));
        Assert.That(shop.IsSelected(white), Is.True);
        ShopItem blue = shop.Items.Single(item => item.Name == "BlueCat");
        Assert.That(blue.DisplayName, Is.EqualTo("Blue Cat"));
        Assert.That(blue.OwnedCount, Is.Zero);
        ShopItem freeze = shop.Items.Single(item => item.Name == ShopFactory.StreakFreezeName);
        Assert.That(freeze.DisplayName, Is.EqualTo("Streak Freeze"));
        Assert.That(freeze.ItemType, Is.EqualTo(ItemType.Consumable));
        Assert.That(freeze.Prize, Is.EqualTo(ShopFactory.StreakFreezePrize));
        Assert.That(freeze.MaxOwnedCount, Is.EqualTo(Account.MaxStreakFreezes));
        Assert.That(freeze.OwnedCount, Is.Zero);
    }

    [Test]
    public void AvailableItems_ContainsOwnedOrAffordableItemsOnly()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores);
        Account account = CreateAccountWithNoFreezes(accountService);
        Shop shop = new ShopFactory(accountService).CreateShop(account);

        Assert.That(
            shop.AvailableItems.Select(item => item.Name),
            Is.EqualTo(new[] { "WhiteCat" }));

        accountService.AddCoins(account, BlueCatPrize);
        Assert.That(
            shop.AvailableItems.Select(item => item.Name),
            Is.EquivalentTo(new[]
            {
                "WhiteCat",
                "BlueCat",
                "CalicoCat",
                "GrayCat",
                "OrangeCat",
                "YellowCat",
                ShopFactory.StreakFreezeName,
                ShopFactory.DoubleXpBoostName,
            }));
    }

    [Test]
    public void Buy_HelperSkin_DeductsCoinsAddsOwnedAndSelects()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores);
        Account account = CreateAccountWithNoFreezes(accountService);
        accountService.AddCoins(account, BlueCatPrize + 25);
        Shop shop = new ShopFactory(accountService).CreateShop(account);
        ShopItem skin = shop.Items.Single(item => item.Name == "BlueCat");

        Assert.That(shop.Buy(skin), Is.True);
        Assert.That(account.Coins, Is.EqualTo(25));
        Assert.That(account.OwnedAssets, Does.Contain("BlueCat"));
        Assert.That(account.SelectedHelperSkin, Is.EqualTo("BlueCat"));
        Assert.That(accountService.GetAccount()!.SelectedHelperSkin, Is.EqualTo("BlueCat"));
        Assert.That(skin.OwnedCount, Is.EqualTo(1));
        Assert.That(shop.IsSelected(skin), Is.True);

        Assert.That(shop.Buy(skin), Is.True);
        Assert.That(account.Coins, Is.EqualTo(25));
        Assert.That(account.SelectedHelperSkin, Is.EqualTo("BlueCat"));
    }

    [Test]
    public void Buy_OwnedHelperSkin_SelectsWithoutChargingAgain()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores);
        Account account = CreateAccountWithNoFreezes(accountService);
        accountService.AddCoins(account, BlueCatPrize);
        Shop shop = new ShopFactory(accountService).CreateShop(account);
        ShopItem blue = shop.Items.Single(item => item.Name == "BlueCat");
        ShopItem white = shop.Items.Single(item => item.Name == "WhiteCat");

        Assert.That(shop.Buy(blue), Is.True);
        Assert.That(account.Coins, Is.Zero);
        Assert.That(account.SelectedHelperSkin, Is.EqualTo("BlueCat"));

        Assert.That(shop.CanBuy(white), Is.True);
        Assert.That(shop.Buy(white), Is.True);
        Assert.That(account.Coins, Is.Zero);
        Assert.That(account.SelectedHelperSkin, Is.EqualTo("WhiteCat"));
        Assert.That(shop.IsSelected(white), Is.True);
        Assert.That(shop.IsSelected(blue), Is.False);
        Assert.That(accountService.GetAccount()!.SelectedHelperSkin, Is.EqualTo("WhiteCat"));
    }

    [Test]
    public void Buy_StreakFreeze_RespectsMaxOwnedCountAndPersists()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores);
        Account account = CreateAccountWithNoFreezes(accountService);
        accountService.AddCoins(account, ShopFactory.StreakFreezePrize * 3);
        Shop shop = new ShopFactory(accountService).CreateShop(account);

        Assert.That(shop.Buy(ShopFactory.StreakFreezeName), Is.True);
        Assert.That(shop.Buy(ShopFactory.StreakFreezeName), Is.True);
        Assert.That(shop.Buy(ShopFactory.StreakFreezeName), Is.False);

        Assert.That(account.StreakFreezes, Is.EqualTo(Account.MaxStreakFreezes));
        Assert.That(account.Coins, Is.EqualTo(ShopFactory.StreakFreezePrize));
        Assert.That(accountService.GetAccount()!.StreakFreezes, Is.EqualTo(Account.MaxStreakFreezes));
    }

    [Test]
    public void Buy_WithInsufficientCoins_FailsWithoutChanges()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores);
        Account account = CreateAccountWithNoFreezes(accountService);
        accountService.AddCoins(account, ShopFactory.StreakFreezePrize - 1);
        Shop shop = new ShopFactory(accountService).CreateShop(account);
        ShopItem freeze = shop.FindItem(ShopFactory.StreakFreezeName)!;

        Assert.That(shop.CanBuy(freeze), Is.False);
        Assert.That(shop.Buy(freeze), Is.False);
        Assert.That(account.Coins, Is.EqualTo(ShopFactory.StreakFreezePrize - 1));
        Assert.That(account.StreakFreezes, Is.Zero);
    }

    [Test]
    public void ShopObject_UsesProvidedItemLambdas()
    {
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 100, 0, 0, ["WhiteCat"]);
        int owned = 0;
        var item = new ShopItem(
            ItemType.HelperAccessory,
            "Hat",
            "Hat",
            40,
            1,
            () => owned,
            () =>
            {
                owned = 1;
                account.AddOwnedAsset("Hat");
                account.SelectHelperAccessory("Hat");
            });
        var shop = new Shop(account, [item]);

        Assert.That(shop.AvailableItems, Does.Contain(item));
        Assert.That(shop.Buy(item), Is.True);
        Assert.That(owned, Is.EqualTo(1));
        Assert.That(account.Coins, Is.EqualTo(60));
        Assert.That(account.SelectedHelperAccessory, Is.EqualTo("Hat"));

        Assert.That(shop.Buy(item), Is.True);
        Assert.That(owned, Is.EqualTo(1));
        Assert.That(account.Coins, Is.EqualTo(60));
    }

    [Test]
    public void ShopObject_ConsumableUsesRepeatedChargesUntilMax()
    {
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 100, 0, 0, ["WhiteCat"]);
        int owned = 0;
        var item = new ShopItem(
            ItemType.Consumable,
            "Potion",
            "Potion",
            30,
            2,
            () => owned,
            () => owned++);
        var shop = new Shop(account, [item]);

        Assert.That(shop.Buy(item), Is.True);
        Assert.That(shop.Buy(item), Is.True);
        Assert.That(shop.Buy(item), Is.False);
        Assert.That(owned, Is.EqualTo(2));
        Assert.That(account.Coins, Is.EqualTo(40));
    }
}
