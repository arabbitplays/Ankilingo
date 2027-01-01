using System.Linq;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Modes;
using Ankilingo.Models.Modes.Session;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Tests;

public class StandardSessionPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private TestTimeProvider _clock = null!;
    private InMemoryStores _stores = null!;
    private CollectionService _collections = null!;
    private AccountService _account = null!;

    [SetUp]
    public void SetUp()
    {
        _clock = new TestTimeProvider(Now);
        _stores = new InMemoryStores();
        _collections = TestServiceConfig.CreateCollectionService(_stores);
        _account = TestAccounts.Register(_stores, clock: _clock);
    }

    [Test]
    public void SwitchingCollectionAndBack_ContinuesFinishedSession_AndRewardsItOnce()
    {
        AddDeck(Collection.DefaultId, "Default deck", unlocked: true, cardCount: 3);
        Collection spanish = _collections.CreateCollection("Spanish");
        AddDeck(spanish.Id, "Spanish deck", unlocked: true, cardCount: 2);
        StandardModeService service = CreateService();

        StandardModeRunner first = service.CreateSessionRunner()!;
        FinishSession(first);
        int coinsAfterFirst = Coins;
        Assert.That(coinsAfterFirst, Is.EqualTo(SessionRewardService.StandardSessionCompletionCoins));

        // New cards that a fresh session would pick up.
        AddDeck(Collection.DefaultId, "More", unlocked: false, cardCount: 5, untouched: true);

        _collections.SetCurrentCollection(spanish.Id);
        StandardModeRunner spanishRunner = service.CreateSessionRunner()!;
        Assert.That(spanishRunner.IsFinished(), Is.False);
        Assert.That(service.IsCurrentSessionFinished(), Is.False);
        FinishSession(spanishRunner);
        Assert.That(Coins, Is.EqualTo(2 * SessionRewardService.StandardSessionCompletionCoins));

        _collections.SetCurrentCollection(Collection.DefaultId);
        Assert.That(service.IsCurrentSessionFinished(), Is.True);
        StandardModeRunner again = service.CreateSessionRunner()!;
        Assert.That(again.IsFinished(), Is.True);
        Assert.That(again.TotalCards, Is.EqualTo(3));
        Assert.That(Coins, Is.EqualTo(2 * SessionRewardService.StandardSessionCompletionCoins));
    }

    [Test]
    public void Session_SurvivesRestart_WithoutAnsweredCards()
    {
        AddDeck(Collection.DefaultId, "Default deck", unlocked: true, cardCount: 3);
        StandardModeRunner runner = CreateService().CreateSessionRunner()!;
        Card answered = runner.PickNewCard();
        runner.AnswerCard(answered, ProgressUpdate.STRONG_INCREASE);
        Card shown = runner.PickNewCard();

        StandardModeRunner restored = CreateService().CreateSessionRunner()!;

        Assert.That(restored, Is.Not.SameAs(runner));
        Assert.That(restored.TotalCards, Is.EqualTo(3));
        Assert.That(restored.CardsAnswered, Is.EqualTo(1));
        Assert.That(restored.CompletedCards, Is.EqualTo(1));
        Assert.That(restored.ReviewCount, Is.EqualTo(2));
        Assert.That(restored.PickNewCard().Id, Is.EqualTo(shown.Id));
        Assert.That(restored.IsFinished(), Is.False);
    }

    [Test]
    public void NextDay_StartsNewSession()
    {
        AddDeck(Collection.DefaultId, "Default deck", unlocked: true, cardCount: 2);
        StandardModeService service = CreateService();
        FinishSession(service.CreateSessionRunner()!);

        foreach (Card card in _stores.Cards.Values.ToArray())
            _stores.Cards[card.Id] = card.WithProgress(card.Progress, Now.AddDays(1));
        _clock.Advance(TimeSpan.FromDays(1));

        Assert.That(service.IsCurrentSessionFinished(), Is.False);
        StandardModeRunner next = service.CreateSessionRunner()!;
        Assert.That(next.IsFinished(), Is.False);
        Assert.That(_stores.StandardSessions.Keys.Select(key => key.Date),
            Is.EqualTo(new[] { DateOnly.FromDateTime(Now.AddDays(1).UtcDateTime) }));
    }

    [Test]
    public void DeletingTheCollectionOfARunningSession_DoesNotFinishIt()
    {
        var events = new EventMessageQueue();
        var registry = new SessionRegistry();
        _collections = TestServiceConfig.CreateCollectionService(_stores, events);
        _ = new SessionUpdater(events, registry, _collections);
        Collection spanish = _collections.CreateCollection("Spanish");
        AddDeck(spanish.Id, "Spanish deck", unlocked: true, cardCount: 2);
        _collections.SetCurrentCollection(spanish.Id);
        StandardModeService service = TestServiceConfig.CreateSessionService(
            _collections, new ProgressService(_clock), new CardService(_clock, _stores), _clock, _stores,
            eventQueue: events, sessionRegistry: registry, accountService: _account);
        StandardModeRunner runner = service.CreateSessionRunner()!;

        Assert.That(_collections.TryDeleteCollection(spanish.Id, out _), Is.True);

        Assert.That(runner.IsFinished(), Is.False);
        Assert.That(Coins, Is.Zero);
    }

    private int Coins => _account.GetAccount()!.Coins;

    private StandardModeService CreateService() =>
        TestServiceConfig.CreateSessionService(
            _collections, new ProgressService(_clock), new CardService(_clock, _stores), _clock, _stores,
            accountService: _account);

    private static void FinishSession(StandardModeRunner runner)
    {
        for (int i = 0; i < 200 && !runner.IsFinished(); i++)
            runner.AnswerCard(runner.PickNewCard(), ProgressUpdate.STRONG_INCREASE);
        Assert.That(runner.IsFinished(), Is.True);
    }

    private void AddDeck(Guid collectionId, string name, bool unlocked, int cardCount, bool untouched = false)
    {
        var deck = new Deck(Guid.NewGuid(), name, collectionId);
        if (unlocked)
            deck.Unlock();
        for (int i = 0; i < cardCount; i++)
        {
            Progress progress = untouched ? Progress.Create() : new Progress(ProgressState.BACKLOG, 3);
            var card = new Card(Guid.NewGuid(), Guid.NewGuid(), progress, Now.AddHours(-1), $"{name} {i}", $"back {i}");
            _stores.AddCardToDeck(deck, card);
        }

        _stores.Decks[deck.Id] = deck;
    }

    private sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public void Advance(TimeSpan delta) => _now += delta;
    }
}
