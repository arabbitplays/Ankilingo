using System.IO;
using System.Linq;
using System.Windows.Input;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Helpers;
using Ankilingo.Models.Helpers.Dtos;
using Ankilingo.Models.Helpers.Sprites;
using Ankilingo.Models.Scheduling;
using Ankilingo.Models.Shopping;
using Ankilingo.Persistence.Json;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class ShopViewModelTests
{
    [Test]
    public void ShopViewModel_BuysAndSelectsSkinsAndUpdatesHelperSpriteSet()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores, "Alice");
        Account account = accountService.GetAccount()!;
        account.AddStreakFreezes(-account.StreakFreezes);
        accountService.AddCoins(account, 10500); // Blue Cat costs 10000
        Shop shop = new ShopFactory(accountService).CreateShop(account);
        HelperService helperService = CreateHelperService(stores, accountService);
        var viewModel = new ShopViewModel(shop, accountService, helperService, null);

        ShopItemViewModel blue = viewModel.Items.Single(item => item.Name == "BlueCat");
        Assert.That(blue.DisplayName, Is.EqualTo("Blue Cat"));
        Assert.That(blue.ActionLabel, Is.EqualTo("Buy"));
        Assert.That(blue.IsActionEnabled, Is.True);

        ((ICommand)blue.BuyCommand).Execute(null);

        Assert.That(account.Coins, Is.EqualTo(500));
        Assert.That(account.SelectedHelperSkin, Is.EqualTo("BlueCat"));
        Assert.That(((HelperSpriteSet)helperService.CurrentSpriteSet).Name, Is.EqualTo("BlueCat"));

        ShopItemViewModel selectedBlue = viewModel.Items.Single(item => item.Name == "BlueCat");
        Assert.That(selectedBlue.ActionLabel, Is.EqualTo("Selected"));
        Assert.That(selectedBlue.IsActionEnabled, Is.False);

        ShopItemViewModel white = viewModel.Items.Single(item => item.Name == "WhiteCat");
        Assert.That(white.ActionLabel, Is.EqualTo("Select"));
        ((ICommand)white.BuyCommand).Execute(null);

        Assert.That(account.Coins, Is.EqualTo(500));
        Assert.That(account.SelectedHelperSkin, Is.EqualTo("WhiteCat"));
        Assert.That(((HelperSpriteSet)helperService.CurrentSpriteSet).Name, Is.EqualTo("WhiteCat"));
    }

    [Test]
    public void ShopViewModel_ShowsAllSkinsEvenWhenAccountCannotAffordThem()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores, "Alice");
        Account account = accountService.GetAccount()!;
        account.AddStreakFreezes(-account.StreakFreezes);
        accountService.SaveAccount(account);
        Shop shop = new ShopFactory(accountService).CreateShop(account);
        var viewModel = new ShopViewModel(shop, accountService, null, null);

        Assert.That(
            viewModel.Items.Select(item => item.Name),
            Is.EquivalentTo(new[]
            {
                "WhiteCat",
                "BlueCat",
                "CalicoCat",
                "GrayCat",
                "OrangeCat",
                "YellowCat",
            }));
        Assert.That(viewModel.Items.Single(item => item.Name == "BlueCat").IsActionEnabled, Is.False);
        Assert.That(
            viewModel.Items.Single(item => item.Name == "BlueCat").PreviewPath,
            Is.EqualTo(Path.Combine(
                AppContext.BaseDirectory,
                "Assets",
                "Helper",
                "BlueCat",
                "Neutral.png")));
    }

    [Test]
    public void ShopViewModel_SwitchesBetweenThreeItemTypeTabs()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores, "Alice");
        Account account = accountService.GetAccount()!;
        Shop shop = new ShopFactory(accountService).CreateShop(account);
        var viewModel = new ShopViewModel(shop, accountService, null, null);

        Assert.That(viewModel.IsSkinsTabSelected, Is.True);
        Assert.That(viewModel.Items.All(item => item.Item.ItemType == ItemType.HelperSkin), Is.True);

        ((ICommand)viewModel.ShowAccessoriesCommand).Execute(null);
        Assert.That(viewModel.IsAccessoriesTabSelected, Is.True);
        Assert.That(viewModel.Items, Is.Empty);
        Assert.That(viewModel.EmptyMessage, Does.Contain("accessories"));

        ((ICommand)viewModel.ShowConsumablesCommand).Execute(null);
        Assert.That(viewModel.IsConsumablesTabSelected, Is.True);
        Assert.That(
            viewModel.Items.Select(item => item.Name),
            Is.EqualTo(new[] { ShopFactory.StreakFreezeName, ShopFactory.DoubleXpBoostName }));

        ((ICommand)viewModel.ShowSkinsCommand).Execute(null);
        Assert.That(viewModel.IsSkinsTabSelected, Is.True);
        Assert.That(viewModel.Items, Has.Count.EqualTo(6));
    }

    [Test]
    public void ShopViewModel_ConsumableAtMaxIsDisabled()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores, "Alice");
        Account account = accountService.GetAccount()!;
        accountService.AddCoins(account, 1000);
        Shop shop = new ShopFactory(accountService).CreateShop(account);
        var viewModel = new ShopViewModel(shop, accountService, null, null);
        ((ICommand)viewModel.ShowConsumablesCommand).Execute(null);

        ShopItemViewModel freeze = viewModel.Items.Single(item => item.Name == ShopFactory.StreakFreezeName);
        Assert.That(freeze.ActionLabel, Is.EqualTo("Maxed"));
        Assert.That(freeze.IsActionEnabled, Is.False);
        Assert.That(freeze.IsOwned, Is.True);
    }

    [Test]
    public void MainViewModel_NavigatesFromAccountToShopAndBack()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores, "Alice");
        var main = new MainViewModel(
            new CollectionService(stores, stores),
            new ProgressService(),
            null,
            null,
            accountService);

        ((ICommand)main.ShowAccountCommand).Execute(null);
        var accountView = (AccountViewModel)main.CurrentViewModel;
        ((ICommand)accountView.OpenShopCommand).Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<ShopViewModel>());
        var shopView = (ShopViewModel)main.CurrentViewModel;
        Assert.That(shopView.Items, Is.Not.Empty);

        ((ICommand)shopView.GoBackCommand).Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<AccountViewModel>());
    }


    [Test]
    public void MainViewModel_AppliesPersistedSelectedSkinToHelperService()
    {
        var stores = new InMemoryStores();
        Account account = new Account(
            Guid.NewGuid(),
            "Alice",
            Streak.Empty,
            0,
            0,
            0,
            ["WhiteCat", "BlueCat"],
            "BlueCat");
        var accountService = TestAccounts.ServiceFor(stores, account);
        HelperService helperService = CreateHelperService(stores, accountService);

        var main = new MainViewModel(
            new CollectionService(stores, stores),
            new ProgressService(),
            null,
            null,
            accountService,
            helperService: helperService);

        Assert.That(((HelperSpriteSet)helperService.CurrentSpriteSet).Name, Is.EqualTo("BlueCat"));
        Assert.That(main.CurrentViewModel, Is.Not.Null);
    }

    private static HelperService CreateHelperService(InMemoryStores stores, AccountService accountService)
    {
        HelperService? helperService = null;
        var factory = new HelperFactory(new Lazy<HelperService>(() => helperService!));
        var repository = new HelperRepository(new EmptyConfigLoader<List<HelperDto>>(), factory);
        helperService = new HelperService(
            repository,
            new GlobalHelperState(),
            stores,
            accountService);
        return helperService;
    }

    private sealed class EmptyConfigLoader<T> : IConfigLoader<T> where T : new()
    {
        public T Load() => new();
    }
}
