using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Modes.Matching;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class LearningModeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void CreateMatchingRunner_UsesOnlyCardsFromUnlockedDecksAndDoesNotUpdateProgress()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);

        Deck unlocked = Deck.Create("Unlocked");
        unlocked.Unlock();
        var eligibleCards = new List<Card>();
        for (int i = 0; i < MatchingService.VisiblePairsPerSession; i++)
        {
            Card card = MakeCard($"UFront{i}", $"UBack{i}", ProgressState.BACKLOG, Now.AddDays(1));
            eligibleCards.Add(card);
            stores.Cards[card.Id] = card;
            stores.AddCardToDeck(unlocked, card);
        }
        stores.Decks[unlocked.Id] = unlocked;

        Deck locked = Deck.Create("Locked");
        for (int i = 0; i < MatchingService.VisiblePairsPerSession; i++)
        {
            Card card = MakeCard($"LFront{i}", $"LBack{i}", ProgressState.BACKLOG, Now.AddDays(1));
            stores.Cards[card.Id] = card;
            stores.AddCardToDeck(locked, card);
        }
        stores.Decks[locked.Id] = locked;

        var service = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        MatchingRunner? runner = service.CreateMatchingRunner();

        Assert.That(runner, Is.Not.Null);
        HashSet<Guid> eligibleIds = eligibleCards.Select(card => card.Id).ToHashSet();
        HashSet<Guid> lockedIds = locked.Cards.Select(card => card.Id).ToHashSet();
        Assert.That(runner!.FrontSlots.Count, Is.EqualTo(MatchingService.VisiblePairsPerSession));
        Assert.That(runner.FrontSlots.Where(option => option is not null).All(option => eligibleIds.Contains(option!.CardId)), Is.True);
        Assert.That(runner.BackSlots.Where(option => option is not null).All(option => !lockedIds.Contains(option!.CardId)), Is.True);
        Assert.That(stores.Cards.Values.All(card => card.DueUtc == Now.AddDays(1)), Is.True);
        Assert.That(stores.Cards.Values.All(card => card.Progress == new Progress(ProgressState.BACKLOG, 2)), Is.True);
    }

    [Test]
    public void CreateSessionRunner_DebugMode_CapsSessionAtFifteenCards()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        for (int i = 0; i < 25; i++)
        {
            Card due = MakeCard($"Front{i}", $"Back{i}", ProgressState.BACKLOG, Now.AddMinutes(-1));
            stores.Cards[due.Id] = due;
            stores.AddCardToDeck(deck, due);
        }
        stores.Decks[deck.Id] = deck;

        StandardModeService learningModeService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            new ProgramOptions { Debug = true });
        StandardModeRunner runner = learningModeService.CreateSessionRunner()!;

        Assert.That(runner.TotalCards, Is.EqualTo(StandardModeService.DebugMaxCardsPerSession));
        Assert.That(runner.TotalCards, Is.EqualTo(15));
    }

    [Test]
    public void CreateSessionRunner_WithoutDebugMode_DoesNotApplyFifteenCardCap()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        for (int i = 0; i < 25; i++)
        {
            Card due = MakeCard($"Front{i}", $"Back{i}", ProgressState.BACKLOG, Now.AddMinutes(-1));
            stores.Cards[due.Id] = due;
            stores.AddCardToDeck(deck, due);
        }
        stores.Decks[deck.Id] = deck;

        StandardModeService learningModeService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores);
        StandardModeRunner runner = learningModeService.CreateSessionRunner()!;

        Assert.That(runner.TotalCards, Is.EqualTo(25));
    }

    [Test]
    public void LearningViewModel_StartStandard_DoesNotStartOrCacheSession_WhenNoCardsAreDue()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);

        StandardModeRunner? standardRunner = null;
        var viewModel = new LearningViewModel(
            sessionService,
            matchingService,
            collectionService,
            runner => standardRunner = runner,
            _ => { });

        // No cards at all, then only a card that is not due today.
        viewModel.StartStandardCommand.Execute(null);
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        Card later = MakeCard("Later", "Back", ProgressState.BACKLOG, Now.AddDays(3));
        stores.Cards[later.Id] = later;
        stores.AddCardToDeck(deck, later);
        stores.Decks[deck.Id] = deck;
        viewModel.StartStandardCommand.Execute(null);

        Assert.That(standardRunner, Is.Null);
        Assert.That(viewModel.StatusText, Is.Not.Empty);
        Assert.That(viewModel.IsStandardSessionFinished, Is.False);

        Card due = MakeCard("Due", "Back", ProgressState.BACKLOG, Now.AddMinutes(-1));
        stores.Cards[due.Id] = due;
        stores.AddCardToDeck(deck, due);
        viewModel.StartStandardCommand.Execute(null);

        Assert.That(standardRunner, Is.Not.Null);
        Assert.That(standardRunner!.TotalCards, Is.EqualTo(1));
        Assert.That(viewModel.StatusText, Is.Empty);
    }

    [Test]
    public void LearningViewModel_ModeButtons_CreateRunnerForSelectedMode()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        for (int i = 0; i < MatchingService.VisiblePairsPerSession; i++)
        {
            Card eligible = MakeCard($"Front{i}", $"Back{i}", ProgressState.BACKLOG, Now.AddDays(1));
            stores.Cards[eligible.Id] = eligible;
            stores.AddCardToDeck(deck, eligible);
        }
        Card dueCard = MakeCard("DueFront", "DueBack", ProgressState.BACKLOG, Now);
        stores.Cards[dueCard.Id] = dueCard;
        stores.AddCardToDeck(deck, dueCard);
        stores.Decks[deck.Id] = deck;

        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);

        StandardModeRunner? standardRunner = null;
        MatchingRunner? matchingRunner = null;
        var viewModel = new LearningViewModel(
            sessionService,
            matchingService,
            collectionService,
            runner => standardRunner = runner,
            runner => matchingRunner = runner);

        viewModel.StartStandardCommand.Execute(null);
        Assert.That(standardRunner, Is.Not.Null);
        Assert.That(matchingRunner, Is.Null);

        viewModel.StartMatchingCommand.Execute(null);
        Assert.That(matchingRunner, Is.Not.Null);
    }

    [Test]
    public void MainViewModel_FinishedGame_ReturnsToLearningView()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        for (int i = 0; i < MatchingService.VisiblePairsPerSession; i++)
        {
            Card eligible = MakeCard($"Front{i}", $"Back{i}", ProgressState.BACKLOG, Now.AddDays(1));
            stores.Cards[eligible.Id] = eligible;
            stores.AddCardToDeck(deck, eligible);
        }
        stores.Decks[deck.Id] = deck;

        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        var main = new MainViewModel(collectionService, progressService, null, sessionService, null, matchingService);

        main.OpenLearningCommand.Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());

        var learning = (LearningViewModel)main.CurrentViewModel;
        learning.StartMatchingCommand.Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<MatchingGameViewModel>());

        clock.Advance(MatchingService.DefaultTimeLimit + TimeSpan.FromSeconds(1));
        ((MatchingGameViewModel)main.CurrentViewModel).Tick();
        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
    }

    [Test]
    public void StandardGameViewModel_AnsweringLastCard_ReturnsToLearningView()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        Card review = MakeCard("Front", "Back", ProgressState.BACKLOG, Now);
        stores.Cards[review.Id] = review;
        var runner = new StandardModeRunner(
            new StandardModeSession([review], []),
            progressService,
            cardService,
            clock);

        bool returned = false;
        var viewModel = new StandardGameViewModel(runner, () => returned = true);

        Assert.That(viewModel.Frontside, Is.EqualTo("Front"));
        Assert.That(viewModel.IsAnswerVisible, Is.False);
        viewModel.ShowAnswerCommand.Execute(null);
        Assert.That(viewModel.IsAnswerVisible, Is.True);
        Assert.That(viewModel.Backside, Is.EqualTo("Back"));

        AnswerOption good = viewModel.AnswerOptions.Single(option => option.Label == "Good");
        good.Command.Execute(null);

        Assert.That(returned, Is.True);
        Assert.That(runner.IsFinished(), Is.True);
    }

    [Test]
    public void MatchingGameViewModel_MatchingAllPairs_FinishesAndReturnsToLearningView()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        const int pairCount = 7;
        for (int i = 0; i < pairCount; i++)
        {
            Card eligible = MakeCard($"Front{i}", $"Back{i}", ProgressState.BACKLOG, Now.AddDays(1));
            stores.Cards[eligible.Id] = eligible;
            stores.AddCardToDeck(deck, eligible);
        }
        stores.Decks[deck.Id] = deck;

        MatchingRunner runner = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores)
            .CreateMatchingRunner()!;

        bool returned = false;
        var viewModel = new MatchingGameViewModel(runner, () => returned = true);

        Assert.That(viewModel.FrontSlots.Count, Is.EqualTo(MatchingService.VisiblePairsPerSession));
        Assert.That(viewModel.FrontSlots.All(slot => slot.HasCard), Is.True);
        Assert.That(viewModel.MatchedCount, Is.Zero);
        Assert.That(viewModel.TotalPairs, Is.EqualTo(pairCount));
        Assert.That(viewModel.MatchesText, Is.EqualTo("0"));
        Assert.That(viewModel.ShowTotalPairs, Is.False);
        Assert.That(viewModel.CurrentStreak, Is.Zero);

        for (int i = 0; i < pairCount; i++)
        {
            MatchingSlotViewModel front = viewModel.FrontSlots.First(slot => slot.HasCard);
            MatchingSlotViewModel back = viewModel.BackSlots.Single(slot => slot.CardId == front.CardId);

            front.SelectCommand.Execute(null);
            Assert.That(front.IsSelected, Is.True);
            back.SelectCommand.Execute(null);

            Assert.That(runner.MatchedCount, Is.EqualTo(i + 1));
            Assert.That(viewModel.MatchedCount, Is.EqualTo(i + 1));
            Assert.That(viewModel.MatchesText, Is.EqualTo((i + 1).ToString()));
            Assert.That(viewModel.CurrentStreak, Is.EqualTo(i + 1));
            Assert.That(viewModel.CurrentStreakText, Is.EqualTo((i + 1).ToString()));

            // Grid stays steady: slots remain in place.
            Assert.That(viewModel.FrontSlots.Count, Is.EqualTo(MatchingService.VisiblePairsPerSession));
            Assert.That(viewModel.BackSlots.Count, Is.EqualTo(MatchingService.VisiblePairsPerSession));

            int openFrontSlots = viewModel.FrontSlots.Count(slot => !slot.HasCard);
            int openBackSlots = viewModel.BackSlots.Count(slot => !slot.HasCard);

            // After 1st match one slot-pair is open; after 2nd they refill in one go.
            if (i == 0)
            {
                Assert.That(openFrontSlots, Is.EqualTo(1));
                Assert.That(openBackSlots, Is.EqualTo(1));
            }
            else if (i == 1)
            {
                Assert.That(openFrontSlots, Is.EqualTo(0));
                Assert.That(openBackSlots, Is.EqualTo(0));
            }
        }

        Assert.That(returned, Is.True);
        Assert.That(viewModel.FrontSlots.All(slot => !slot.HasCard), Is.True);
        Assert.That(viewModel.BackSlots.All(slot => !slot.HasCard), Is.True);
    }

    [Test]
    public void MatchingGameViewModel_UpdatesMatchesAndResetsStreakOnWrongMatch()
    {
        var clock = new TestTimeProvider(Now);
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        Guid thirdId = Guid.NewGuid();
        var session = new MatchingSession(
            [
                new MatchingPair(firstId, "A", "1"),
                new MatchingPair(secondId, "B", "2"),
                new MatchingPair(thirdId, "C", "3"),
            ],
            TimeSpan.FromMinutes(1),
            clock,
            new Random(1),
            visiblePairCount: 3);
        var runner = new MatchingRunner(session);
        var viewModel = new MatchingGameViewModel(runner, () => { });

        Assert.That(viewModel.MatchedCount, Is.Zero);
        Assert.That(viewModel.TotalPairs, Is.EqualTo(3));
        Assert.That(viewModel.MatchesText, Is.EqualTo("0"));
        Assert.That(viewModel.TotalPairsText, Is.EqualTo("3"));
        Assert.That(viewModel.CurrentStreak, Is.Zero);

        SelectMatch(viewModel, firstId);
        Assert.That(viewModel.MatchedCount, Is.EqualTo(1));
        Assert.That(viewModel.MatchesText, Is.EqualTo("1"));
        Assert.That(viewModel.CurrentStreak, Is.EqualTo(1));

        SelectMatch(viewModel, secondId, thirdId);
        Assert.That(viewModel.MatchedCount, Is.EqualTo(1));
        Assert.That(viewModel.MatchesText, Is.EqualTo("1"));
        Assert.That(viewModel.CurrentStreak, Is.Zero);

        SelectMatch(viewModel, secondId);
        Assert.That(viewModel.MatchedCount, Is.EqualTo(2));
        Assert.That(viewModel.MatchesText, Is.EqualTo("2"));
        Assert.That(viewModel.CurrentStreak, Is.EqualTo(1));
    }

    private static void SelectMatch(MatchingGameViewModel viewModel, Guid frontId, Guid? backId = null)
    {
        MatchingSlotViewModel front = viewModel.FrontSlots.Single(slot => slot.CardId == frontId);
        MatchingSlotViewModel back = viewModel.BackSlots.Single(slot => slot.CardId == (backId ?? frontId));
        front.SelectCommand.Execute(null);
        back.SelectCommand.Execute(null);
    }

    [Test]
    public void MatchingGameViewModel_DebugMode_ShowsTotalPairs()
    {
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        var session = new MatchingSession(
            [
                new MatchingPair(firstId, "A", "1"),
                new MatchingPair(secondId, "B", "2"),
            ],
            TimeSpan.FromMinutes(1),
            new TestTimeProvider(Now),
            new Random(1),
            visiblePairCount: 2);
        var runner = new MatchingRunner(session);
        var viewModel = new MatchingGameViewModel(
            runner,
            () => { },
            options: new ProgramOptions { Debug = true });

        Assert.That(viewModel.ShowTotalPairs, Is.True);
        Assert.That(viewModel.MatchesText, Is.EqualTo("0"));
        Assert.That(viewModel.TotalPairsText, Is.EqualTo("2"));

        SelectMatch(viewModel, firstId);

        Assert.That(viewModel.MatchesText, Is.EqualTo("1"));
        Assert.That(viewModel.TotalPairsText, Is.EqualTo("2"));
    }

    [Test]
    public void MatchingGameViewModel_ShowsOnlyFirstLine()
    {
        Assert.That(MatchingSlotViewModel.FirstLine("line one\nline two"), Is.EqualTo("line one"));
        Assert.That(MatchingSlotViewModel.FirstLine("\n  second  \nthird"), Is.EqualTo("second"));
        Assert.That(MatchingSlotViewModel.FirstLine("single"), Is.EqualTo("single"));
    }

    private static Card MakeCard(string front, string back, ProgressState state, DateTimeOffset dueUtc) =>
        new(Guid.NewGuid(), Guid.NewGuid(), new Progress(state, 2), dueUtc, front, back);

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;

        public TestTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
