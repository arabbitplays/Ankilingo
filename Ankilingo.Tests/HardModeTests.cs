using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Modes.Hard;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class HardModeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void Service_RandomlySelectsFromHundredMostLapsedUnlockedCards()
    {
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        Deck unlocked = Deck.Create("Unlocked");
        unlocked.Unlock();
        var unlockedCards = new List<Card>();
        for (int lapses = 0; lapses < 112; lapses++)
        {
            Card card = MakeCard($"Front{lapses}", $"Back{lapses}", lapses);
            unlockedCards.Add(card);
            stores.Cards[card.Id] = card;
            stores.AddCardToDeck(unlocked, card);
        }
        stores.Decks[unlocked.Id] = unlocked;

        Deck locked = Deck.Create("Locked");
        Card lockedHardest = MakeCard("LockedFront", "LockedBack", lapses: 100);
        stores.Cards[lockedHardest.Id] = lockedHardest;
        stores.AddCardToDeck(locked, lockedHardest);
        stores.Decks[locked.Id] = locked;

        var service = TestServiceConfig.CreateHardModeService(collectionService, new Random(1), stores);
        HardModeSession? session = service.CreateSession();
        HardModeSession? nextSession = service.CreateSession();

        Assert.That(session, Is.Not.Null);
        Assert.That(session!.Cards, Has.Count.EqualTo(HardModeService.MaxCardsPerSession));
        Assert.That(session.Cards.All(card => card.Lapses >= 12), Is.True);
        Assert.That(session.Cards.All(card => card.Lapses < 112), Is.True);
        Assert.That(nextSession, Is.Not.Null);
        Assert.That(nextSession!.Cards.Select(card => card.Id), Is.Not.EquivalentTo(session.Cards.Select(card => card.Id)));
        Assert.That(session.Cards.Any(card => card.Id == lockedHardest.Id), Is.False);
        Assert.That(session.Cards.All(card => unlockedCards.Contains(card)), Is.True);
    }

    [Test]
    public void Service_ReturnsNullWhenNoUnlockedCardsExist()
    {
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        Deck locked = Deck.Create("Locked");
        Card card = MakeCard("Front", "Back", 5);
        stores.AddCardToDeck(locked, card);
        stores.Decks[locked.Id] = locked;
        var service = TestServiceConfig.CreateHardModeService(collectionService, new Random(1), stores);

        Assert.That(service.CreateSession(), Is.Null);
        Assert.That(service.CreateRunner(), Is.Null);
    }

    [Test]
    public void Runner_FalseAnswerRequeuesCardWithDifferentJobAndDoesNotTouchCard()
    {
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(HardModeSessionFinished));
        Card card = MakeCard("Front", "Back", lapses: 5);
        var session = new HardModeSession([card], new Random(1));
        var runner = new HardModeRunner(session, queue);

        HardModePrompt first = runner.PickNewCard();
        Assert.That(first.Card.Id, Is.EqualTo(card.Id));
        Assert.That(first.JobDescription, Is.Not.Empty);
        Assert.That(runner.CurrentPrompt, Is.EqualTo(first));

        runner.AnswerCard(first, HardModeAnswer.False);

        Assert.That(runner.FalseAnswers, Is.EqualTo(1));
        Assert.That(runner.CardsAnswered, Is.EqualTo(1));
        Assert.That(runner.CompletedCards, Is.Zero);
        Assert.That(runner.IsFinished(), Is.False);
        Assert.That(events, Is.Empty);
        Assert.That(card.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 2)));
        Assert.That(card.DueUtc, Is.EqualTo(Now.AddDays(1)));
        Assert.That(card.Lapses, Is.EqualTo(5));

        HardModePrompt second = runner.PickNewCard();
        Assert.That(second.Card.Id, Is.EqualTo(card.Id));
        Assert.That(second.Job, Is.Not.EqualTo(first.Job));

        runner.AnswerCard(second, HardModeAnswer.False);
        HardModePrompt third = runner.PickNewCard();
        Assert.That(third.Job, Is.Not.EqualTo(second.Job));
        Assert.That(runner.FalseAnswers, Is.EqualTo(2));

        runner.AnswerCard(third, HardModeAnswer.Correct);

        Assert.That(runner.CompletedCards, Is.EqualTo(1));
        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0], Is.EqualTo(new HardModeSessionFinished(1, 2)));
    }

    [Test]
    public void Runner_CompletesSessionAndPublishesEventOnce()
    {
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(HardModeSessionFinished));
        Card first = MakeCard("Front1", "Back1", lapses: 3);
        Card second = MakeCard("Front2", "Back2", lapses: 2);
        var session = new HardModeSession([first, second], new Random(2));
        int finishedCallbacks = 0;
        var runner = new HardModeRunner(session, queue, () => finishedCallbacks++);

        HardModePrompt prompt1 = runner.PickNewCard();
        runner.AnswerCard(prompt1, HardModeAnswer.Correct);
        Assert.That(runner.IsFinished(), Is.False);

        runner.AnswerCard(runner.PickNewCard(), HardModeAnswer.False);
        runner.AnswerCard(runner.PickNewCard(), HardModeAnswer.Correct);

        Assert.That(runner.CompletedCards, Is.EqualTo(2));
        Assert.That(runner.CardsAnswered, Is.EqualTo(3));
        Assert.That(runner.FalseAnswers, Is.EqualTo(1));
        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(finishedCallbacks, Is.EqualTo(1));
        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0], Is.EqualTo(new HardModeSessionFinished(2, 1)));
    }

    [Test]
    public void Runner_RemovingLastCards_FinishesSessionAndGrantsRewardOnce()
    {
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(HardModeSessionFinished));
        Card first = MakeCard("Front1", "Back1", lapses: 3);
        Card second = MakeCard("Front2", "Back2", lapses: 2);
        int rewards = 0;
        var runner = new HardModeRunner(
            new HardModeSession([first, second], new Random(2)), queue, () => ++rewards * 20);

        HardModePrompt shown = runner.PickNewCard();
        Card queued = shown.Card.Id == first.Id ? second : first;
        runner.RemoveCards([queued.Id]);
        Assert.That(runner.IsFinished(), Is.False);
        Assert.That(rewards, Is.Zero);

        runner.RemoveCards([shown.Card.Id]);
        runner.RemoveCards([shown.Card.Id]);

        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(rewards, Is.EqualTo(1));
        Assert.That(runner.RewardCoinsGranted, Is.EqualTo(20));
        Assert.That(events, Is.EqualTo(new EventMessage[] { new HardModeSessionFinished(0, 0) }));
    }

    [Test]
    public void GameViewModel_ShowsCardAndJobAndHandlesFalseAndCorrectAnswers()
    {
        Card card = MakeCard("Front", "Back", lapses: 4);
        var runner = new HardModeRunner(new HardModeSession([card], new Random(1)));
        bool finished = false;
        var viewModel = new HardModeGameViewModel(runner, () => finished = true);

        Assert.That(viewModel.Frontside, Is.EqualTo("Front"));
        Assert.That(viewModel.Backside, Is.EqualTo("Back"));
        Assert.That(viewModel.JobDescription, Is.Not.Empty);
        Assert.That(viewModel.IsAnswerVisible, Is.False);
        Assert.That(viewModel.CompletedCards, Is.Zero);
        Assert.That(viewModel.TotalCards, Is.EqualTo(1));
        Assert.That(viewModel.ProgressText, Is.EqualTo("0%"));

        viewModel.Answer(HardModeAnswer.Correct);
        Assert.That(runner.CardsAnswered, Is.Zero);

        string firstJob = viewModel.JobDescription;
        viewModel.ShowAnswerCommand.Execute(null);
        Assert.That(viewModel.IsAnswerVisible, Is.True);

        viewModel.AnswerFalseCommand.Execute(null);
        Assert.That(runner.FalseAnswers, Is.EqualTo(1));
        Assert.That(runner.CompletedCards, Is.Zero);
        Assert.That(viewModel.IsAnswerVisible, Is.False);
        Assert.That(viewModel.JobDescription, Is.Not.EqualTo(firstJob));
        Assert.That(viewModel.ProgressText, Is.EqualTo("0%"));
        Assert.That(finished, Is.False);

        viewModel.ShowAnswerCommand.Execute(null);
        viewModel.AnswerCorrectCommand.Execute(null);

        Assert.That(runner.CompletedCards, Is.EqualTo(1));
        Assert.That(viewModel.CompletedCards, Is.EqualTo(1));
        Assert.That(viewModel.ProgressText, Is.EqualTo("100%"));
        Assert.That(viewModel.IsAnswerVisible, Is.True);
        Assert.That(finished, Is.True);
    }

    [Test]
    public void GameViewModel_LeavingEarlyInvokesFinishedCallbackOnce()
    {
        Card first = MakeCard("Front1", "Back1", lapses: 2);
        Card second = MakeCard("Front2", "Back2", lapses: 1);
        var runner = new HardModeRunner(new HardModeSession([first, second], new Random(1)));
        int finishedCallbacks = 0;
        var viewModel = new HardModeGameViewModel(runner, () => finishedCallbacks++);

        viewModel.GoBackCommand.Execute(null);
        viewModel.GoBackCommand.Execute(null);

        Assert.That(finishedCallbacks, Is.EqualTo(1));
        Assert.That(runner.IsFinished(), Is.False);
    }

    [Test]
    public void LearningViewModel_StartHardMode_CreatesRunnerFromHardModeService()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        Card card = MakeCard("Front", "Back", lapses: 3);
        stores.Cards[card.Id] = card;
        stores.AddCardToDeck(deck, card);
        stores.Decks[deck.Id] = deck;

        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        var hardModeService = TestServiceConfig.CreateHardModeService(collectionService, new Random(1), stores);
        HardModeRunner? hardModeRunner = null;
        var viewModel = new LearningViewModel(
            sessionService,
            matchingService,
            collectionService,
            _ => { },
            _ => { },
            hardModeService: hardModeService,
            startHardModeGame: runner => hardModeRunner = runner);

        viewModel.StartHardModeCommand.Execute(null);

        Assert.That(hardModeRunner, Is.Not.Null);
        Assert.That(hardModeRunner!.TotalCards, Is.EqualTo(1));
        Assert.That(viewModel.StatusText, Is.Empty);
    }

    [Test]
    public void MainViewModel_HardModeCompletion_ReturnsToLearningAndShowsCelebration()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        Card card = MakeCard("Front", "Back", lapses: 3);
        stores.Cards[card.Id] = card;
        stores.AddCardToDeck(deck, card);
        stores.Decks[deck.Id] = deck;

        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        var hardModeService = TestServiceConfig.CreateHardModeService(collectionService, new Random(1), stores);
        var main = new MainViewModel(
            collectionService,
            progressService,
            null,
            sessionService,
            null,
            matchingService,
            hardModeService: hardModeService);

        main.OpenLearningCommand.Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        ((LearningViewModel)main.CurrentViewModel).StartHardModeCommand.Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<HardModeGameViewModel>());

        var game = (HardModeGameViewModel)main.CurrentViewModel;
        game.ShowAnswerCommand.Execute(null);
        game.AnswerCorrectCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.True);
        Assert.That(main.Celebration.Title, Is.EqualTo("Hard mode complete!"));
    }

    [Test]
    public void MainViewModel_HardModeLeavingEarly_ReturnsToLearningWithoutCelebration()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        Card card = MakeCard("Front", "Back", lapses: 3);
        stores.Cards[card.Id] = card;
        stores.AddCardToDeck(deck, card);
        stores.Decks[deck.Id] = deck;

        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        var hardModeService = TestServiceConfig.CreateHardModeService(collectionService, new Random(1), stores);
        var main = new MainViewModel(
            collectionService,
            progressService,
            null,
            sessionService,
            null,
            matchingService,
            hardModeService: hardModeService);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartHardModeCommand.Execute(null);
        var game = (HardModeGameViewModel)main.CurrentViewModel;

        game.GoBackCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.False);
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;

        public TestTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }

    [Test]
    public void JobDescriptions_AreDefinedForEveryJob()
    {
        foreach (HardModeJob job in Enum.GetValues<HardModeJob>())
        {
            Assert.That(HardModeJobText.GetDescription(job), Is.Not.Empty);
        }
    }

    [Test]
    public void GameViewModel_ExposesCardNotes()
    {
        Card card = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Progress(ProgressState.BACKLOG, 2),
            Now.AddDays(1),
            "Front",
            "Back",
            notes: "Card notes");
        var runner = new HardModeRunner(new HardModeSession([card], new Random(1)));

        var viewModel = new HardModeGameViewModel(runner, () => { });

        Assert.That(viewModel.Notes, Is.EqualTo("Card notes"));
        Assert.That(viewModel.HasNotes, Is.True);
    }

    private static Card MakeCard(string front, string back, int lapses)
    {
        return new Card(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Progress(ProgressState.BACKLOG, 2),
            Now.AddDays(1),
            front,
            back,
            lapses: lapses);
    }
}
