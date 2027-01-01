using System;
using System.Linq;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.matching;
using Ankilingo.Models.progress;
using Ankilingo.Models.session;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class AccountAndRewardTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void AddStreakFreezes_ClampsToCap()
    {
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 0, 0, 1);

        account.AddStreakFreezes(5);

        Assert.That(account.StreakFreezes, Is.EqualTo(Account.MaxStreakFreezes));
    }

    [Test]
    public void AddCoins_PersistsUpdatedBalance()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var accountService = TestAccounts.Register(stores, "Alice", clock);
        Account account = accountService.GetAccount()!;
        int initialCoins = account.Coins;

        accountService.AddCoins(account, 30);

        Assert.That(account.Coins, Is.EqualTo(initialCoins + 30));
        Assert.That(accountService.GetAccount()!.Coins, Is.EqualTo(initialCoins + 30));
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
        stores.AddCardToDeck(deck, card);
        stores.Decks[deck.Id] = deck;

        Account account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 50, 0, 0);
        var accountService = TestAccounts.ServiceFor(stores, account, clock);
        var sessionService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores, accountService: accountService);
        var matchingService = TestServiceConfig.CreateMatchingService(
            collectionService, clock, new Random(1), stores, accountService: accountService);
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
        var runner = new StandardModeRunner(
            new StandardModeSession([card], []),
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
