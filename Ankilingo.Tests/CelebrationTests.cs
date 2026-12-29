using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Ankilingo.Animations;
using Ankilingo.Models;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.matching;
using Ankilingo.Models.progress;
using Ankilingo.Models.session;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class CelebrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void CelebrationViewModel_ShowThenDismiss_TogglesVisibility()
    {
        var viewModel = new CelebrationViewModel();

        viewModel.Show(LottieAnimations.LessonComplete, "Done", "All finished");

        Assert.That(viewModel.IsVisible, Is.True);
        Assert.That(viewModel.AnimationPath, Is.EqualTo(LottieAnimations.LessonComplete));
        Assert.That(viewModel.Title, Is.EqualTo("Done"));
        Assert.That(viewModel.Message, Is.EqualTo("All finished"));

        viewModel.DismissCommand.Execute(null);

        Assert.That(viewModel.IsVisible, Is.False);
    }

    [Test]
    public void LottieAnimations_PointToBundledValidLottieFiles()
    {
        AssertValidAnimation(LottieAnimations.LessonComplete, "lesson-complete.json");
        AssertValidAnimation(LottieAnimations.StreakFlame, "streak-flame.json");
    }

    [Test]
    public void StandardSessionCompletion_ShowsLessonCompleteCelebration()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = new CollectionService(stores, stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        Card review = MakeCard("Front", "Back", ProgressState.BACKLOG, Now);
        stores.Cards[review.Id] = review;
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        deck.AddCard(review);
        stores.Decks[deck.Id] = deck;

        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        var main = new MainViewModel(collectionService, progressService, null, sessionService, null, matchingService);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartStandardCommand.Execute(null);
        var game = (StandardGameViewModel)main.CurrentViewModel;

        game.ShowAnswerCommand.Execute(null);
        game.AnswerOptions.Single(option => option.Label == "Good").Command.Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.True);
        Assert.That(main.Celebration.AnimationPath, Is.EqualTo(LottieAnimations.LessonComplete));
        Assert.That(main.Celebration.Title, Is.Not.Empty);

        main.Celebration.DismissCommand.Execute(null);
        Assert.That(main.Celebration.IsVisible, Is.False);
    }

    [Test]
    public void StandardSessionLeavingEarly_DoesNotShowCelebration()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = new CollectionService(stores, stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        Card first = MakeCard("Front 1", "Back 1", ProgressState.BACKLOG, Now);
        Card second = MakeCard("Front 2", "Back 2", ProgressState.BACKLOG, Now);
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        foreach (Card card in new[] { first, second })
        {
            stores.Cards[card.Id] = card;
            deck.AddCard(card);
        }
        stores.Decks[deck.Id] = deck;

        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        var main = new MainViewModel(collectionService, progressService, null, sessionService, null, matchingService);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartStandardCommand.Execute(null);
        var game = (StandardGameViewModel)main.CurrentViewModel;

        game.GoBackCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.False);
    }

    [Test]
    public void MatchingGameCompletion_ShowsCelebration()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = new CollectionService(stores, stores);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        for (int i = 0; i < MatchingService.VisiblePairsPerSession; i++)
        {
            Card card = MakeCard($"Front{i}", $"Back{i}", ProgressState.BACKLOG, Now.AddDays(1));
            stores.Cards[card.Id] = card;
            deck.AddCard(card);
        }
        stores.Decks[deck.Id] = deck;

        var sessionService = TestServiceConfig.CreateSessionService(collectionService, progressService, cardService, clock, stores);
        var matchingService = TestServiceConfig.CreateMatchingService(collectionService, clock, new Random(1), stores);
        var main = new MainViewModel(collectionService, progressService, null, sessionService, null, matchingService);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartMatchingCommand.Execute(null);
        var game = (MatchingGameViewModel)main.CurrentViewModel;

        while (game.FrontSlots.FirstOrDefault(slot => slot.HasCard) is { } front)
        {
            MatchingSlotViewModel back = game.BackSlots.Single(slot => slot.CardId == front.CardId);
            front.SelectCommand.Execute(null);
            back.SelectCommand.Execute(null);
        }

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.True);
        Assert.That(main.Celebration.AnimationPath, Is.EqualTo(LottieAnimations.LessonComplete));
    }

    private static void AssertValidAnimation(string uri, string fileName)
    {
        Assert.That(uri, Is.EqualTo($"avares://Ankilingo/Assets/Animations/{fileName}"));

        string assetsDir = Path.GetFullPath(
            Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "Ankilingo", "Assets", "Animations"));
        string path = Path.Combine(assetsDir, fileName);
        Assert.That(File.Exists(path), Is.True, $"Missing Lottie asset: {path}");

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.That(document.RootElement.TryGetProperty("layers", out JsonElement layers), Is.True);
        Assert.That(layers.GetArrayLength(), Is.GreaterThan(0));
    }

    private static Card MakeCard(string front, string back, ProgressState state, DateTimeOffset dueUtc) =>
        new(Guid.NewGuid(), Guid.NewGuid(), new Progress(state, 2), dueUtc, front, back);

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;

        public TestTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
