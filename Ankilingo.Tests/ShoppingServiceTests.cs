using System;
using System.Linq;
using System.Windows.Input;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.matching;
using Ankilingo.Models.progress;
using Ankilingo.Models.session;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class ShoppingServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void BuyStreakFreeze_DeductsCoinsAndAddsFreeze()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var accountService = new AccountService(stores, clock);
        Account account = accountService.CreateAccount("Alice");
        accountService.AddCoins(account, ShoppingService.StreakFreezePrice);
        account.AddStreakFreezes(-account.StreakFreezes);
        accountService.SaveAccount(account);
        var shopping = new ShoppingService();

        bool bought = shopping.BuyStreakFreezes(account, 1);

        Assert.That(bought, Is.True);
        Assert.That(account.Coins, Is.Zero);
        Assert.That(account.StreakFreezes, Is.EqualTo(1));
    }

    [Test]
    public void BuyStreakFreeze_WhenNotEnoughCoins_FailsWithoutChanges()
    {
        var stores = new InMemoryStores();
        var accountService = new AccountService(stores, new FixedLocalTimeProvider(Now));
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 10, 0);
        accountService.SaveAccount(account);
        var shopping = new ShoppingService();

        Assert.That(shopping.BuyStreakFreezes(account, 1), Is.False);
        Assert.That(account.Coins, Is.EqualTo(10));
        Assert.That(account.StreakFreezes, Is.Zero);
    }

    [Test]
    public void BuyStreakFreeze_WhenAtCap_FailsWithoutChanges()
    {
        var stores = new InMemoryStores();
        var accountService = new AccountService(stores, new FixedLocalTimeProvider(Now));
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 1000, Account.MaxStreakFreezes);
        accountService.SaveAccount(account);
        var shopping = new ShoppingService();

        Assert.That(shopping.BuyStreakFreezes(account, 1), Is.False);
        Assert.That(account.Coins, Is.EqualTo(1000));
        Assert.That(account.StreakFreezes, Is.EqualTo(Account.MaxStreakFreezes));
    }

    [Test]
    public void AddStreakFreezes_ClampsToCap()
    {
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 0, 1);

        account.AddStreakFreezes(5);

        Assert.That(account.StreakFreezes, Is.EqualTo(Account.MaxStreakFreezes));
    }

    [Test]
    public void AddCoins_PersistsUpdatedBalance()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var accountService = new AccountService(stores, clock);
        Account account = accountService.CreateAccount("Alice");
        int initialCoins = account.Coins;

        accountService.AddCoins(account, 30);

        Assert.That(account.Coins, Is.EqualTo(initialCoins + 30));
        Assert.That(accountService.GetAccount()!.Coins, Is.EqualTo(initialCoins + 30));
    }

    [Test]
    public void AccountViewModel_ShowsFreezeCapacityAndBuysFreezeFromShop()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var accountService = new AccountService(stores, clock);
        var shopping = new ShoppingService();
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 500, 0);
        accountService.SaveAccount(account);
        AccountInfo info = accountService.GetAccountInfo(account);
        var viewModel = new AccountViewModel(accountService, info, null, shopping);

        Assert.That(viewModel.StreakFreezesDisplay, Is.EqualTo("0/2"));
        Assert.That(viewModel.StreakFreezePrice, Is.EqualTo(200));
        Assert.That(viewModel.CanBuyStreakFreeze, Is.True);

        ((ICommand)viewModel.BuyStreakFreezeCommand).Execute(null);

        Assert.That(viewModel.StreakFreezesDisplay, Is.EqualTo("1/2"));
        Assert.That(viewModel.Coins, Is.EqualTo(300));
        Assert.That(accountService.GetAccount()!.StreakFreezes, Is.EqualTo(1));

        ((ICommand)viewModel.BuyStreakFreezeCommand).Execute(null);

        Assert.That(viewModel.StreakFreezesDisplay, Is.EqualTo("2/2"));
        Assert.That(viewModel.CanBuyStreakFreeze, Is.False);
        Assert.That(viewModel.HasMaxStreakFreezes, Is.True);
    }

    [Test]
    public void CompletingStandardSession_AwardsCoinsAndShowsRewardInPopup()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var collectionService = new CollectionService(stores, stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var card = new Card(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Progress(ProgressState.BACKLOG, 2),
            Now,
            "Front",
            "Back");
        stores.Cards[card.Id] = card;
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        deck.AddCard(card);
        stores.Decks[deck.Id] = deck;

        var accountService = new AccountService(stores, clock);
        Account account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 50, 0);
        accountService.SaveAccount(account);
        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        var main = new MainViewModel(
            collectionService,
            progressService,
            null,
            sessionService,
            accountService,
            matchingService);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartStandardCommand.Execute(null);
        var game = (StandardGameViewModel)main.CurrentViewModel;

        game.ShowAnswerCommand.Execute(null);
        game.AnswerOptions.Single(option => option.Label == "Good").Command.Execute(null);

        Assert.That(accountService.GetAccount()!.Coins, Is.EqualTo(150));
        Assert.That(main.Celebration.IsVisible, Is.True);
        Assert.That(main.Celebration.Message, Does.Contain("+100 Marx"));
    }

    [Test]
    public void SessionRunner_InvokesOnFinishLambdaWhenLastCardIsAnswered()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var card = new Card(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Progress(ProgressState.BACKLOG, 2),
            Now,
            "Front",
            "Back");
        int finishCalls = 0;
        var runner = new SessionRunner(
            new LearningSession([card], []),
            progressService,
            cardService,
            clock,
            () => finishCalls++);

        Card picked = runner.PickNewCard();
        runner.AnswerCard(picked, ProgressUpdate.INCREASE);

        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(finishCalls, Is.EqualTo(1));
    }

    private sealed class FixedLocalTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedLocalTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
