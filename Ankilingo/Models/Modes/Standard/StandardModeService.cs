using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Modes.Session;
using Ankilingo.Models.Scheduling;
using NLog;

namespace Ankilingo.Models.Modes.Standard;

public class StandardModeService : ISessionSynchronizer
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    public const int DayStartHour = LocalDay.StartHour;
    public const int DefaultMaxCardsPerSession = 100;
    public const int DebugMaxCardsPerSession = 15;
    private readonly AccountContext _accountContext;
    private readonly CardService _cardService;

    private readonly CollectionService _collectionService;
    private readonly ProgramOptions _options;
    private readonly EventMessageQueue _eventQueue;
    private readonly SessionRewardService _sessionRewardService;

    private readonly int _maxUntouchedCardsPerSession = 20;
    private readonly ProgressService _progressService;
    private readonly IStandardSessionStore _sessionStore;
    private readonly TimeProvider _timeProvider;
    private StandardModeRunner? _currentRunner;
    private (Guid CollectionId, DateOnly Date)? _currentRunnerKey;

    public StandardModeService(
        CollectionService collectionService,
        ProgressService progressService,
        CardService cardService,
        TimeProvider timeProvider,
        EventMessageQueue eventQueue,
        SessionRewardService sessionRewardService,
        ProgramOptions options,
        SessionRegistry sessionRegistry,
        IStandardSessionStore sessionStore,
        AccountContext accountContext)
    {
        ArgumentNullException.ThrowIfNull(sessionRegistry);
        _sessionStore = sessionStore ?? throw new ArgumentNullException(nameof(sessionStore));
        _accountContext = accountContext ?? throw new ArgumentNullException(nameof(accountContext));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _progressService = progressService ?? throw new ArgumentNullException(nameof(progressService));
        _cardService = cardService ?? throw new ArgumentNullException(nameof(cardService));
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
        _sessionRewardService = sessionRewardService ?? throw new ArgumentNullException(nameof(sessionRewardService));
        sessionRegistry.Register(this);
        _collectionService.CurrentCollectionChanged += _ => InvalidateCurrentSession();
    }

    /// <summary>Whether today's session of the current collection is done.</summary>
    public bool IsCurrentSessionFinished() => FindTodaysRunner()?.IsFinished() == true;

    /// <summary>
    ///     Drops the cached runner, such as after a collection switch. The session itself stays
    ///     stored, so coming back to its collection on the same day continues it.
    /// </summary>
    public void InvalidateCurrentSession()
    {
        _currentRunner = null;
        _currentRunnerKey = null;
    }

    /// <summary>
    ///     Applies a persisted card deletion or edit to the cached standard session runner.
    ///     The runner object is kept stable so active game views continue to hold the same
    ///     session while its queues and current card are updated in place.
    /// </summary>
    public void DeleteCard(Guid cardId)
    {
        _currentRunner?.RemoveCards([cardId]);
    }

    public void EditCard(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        _currentRunner?.UpdateCards([card]);
    }

    /// <summary>
    ///     Returns today's session runner of the current collection: the stored session when one
    ///     was started today, else a new one. Each collection gets one session per day, so a
    ///     finished session is returned as it is. Returns null, and stores nothing, when there is no
    ///     card to study, so a later call can still start a session once cards are added or due.
    /// </summary>
    public StandardModeRunner? CreateSessionRunner()
    {
        if (FindTodaysRunner() is { } existing) return existing;

        var now = _timeProvider.GetLocalNow();
        var key = (_collectionService.CurrentCollectionId, GetSessionDate(now));
        var session = CreateLearningSession(now);
        if (session.InitialReviewCount + session.InitialUntouchedCount == 0)
        {
            Logger.Info("Standard session could not start: no cards to study on {0}.", key.Item2);
            return null;
        }

        StandardModeRunner runner = CreateRunner(session, key, restoredState: null);
        SaveSession(runner, key);
        Logger.Info(
            "Standard session started for {0}: {1} review cards and {2} untouched cards.",
            key.Item2,
            session.InitialReviewCount,
            session.InitialUntouchedCount);
        return runner;
    }

    /// <summary>Today's runner of the current collection from the cache or the store, or null if none was started.</summary>
    private StandardModeRunner? FindTodaysRunner()
    {
        var key = (_collectionService.CurrentCollectionId, GetSessionDate(_timeProvider.GetLocalNow()));
        if (_currentRunner is not null && _currentRunnerKey == key)
            return _currentRunner;

        InvalidateCurrentSession();
        StoredStandardSession? stored = _sessionStore.Read(_accountContext.AccountId, key.Item1, key.Item2);
        if (stored is null)
            return null;

        StandardModeRunner runner = CreateRunner(RestoreSession(stored), key, stored);
        Logger.Info("Standard session of {0} continued.", key.Item2);
        return runner;
    }

    private StandardModeRunner CreateRunner(
        StandardModeSession session,
        (Guid CollectionId, DateOnly Date) key,
        StoredStandardSession? restoredState)
    {
        _currentRunner = new StandardModeRunner(
            session,
            _progressService,
            _cardService,
            _timeProvider,
            eventQueue: _eventQueue,
            onFinish: _sessionRewardService.AwardStandardSessionCompletion,
            onChanged: changed => SaveSession(changed, key),
            restoredState: restoredState);
        _currentRunnerKey = key;
        return _currentRunner;
    }

    private void SaveSession(StandardModeRunner runner, (Guid CollectionId, DateOnly Date) key) =>
        _sessionStore.Save(_accountContext.AccountId, runner.ToStored(key.CollectionId, key.Date));

    /// <summary>Rebuilds a stored session from the account's current cards; deleted cards are left out.</summary>
    private StandardModeSession RestoreSession(StoredStandardSession stored)
    {
        IReadOnlyDictionary<Guid, Card> cards = _cardService.GetCards(stored.Cards.Select(card => card.CardId).ToArray());
        var pendingReview = new List<Card>();
        var pendingUntouched = new List<Card>();
        var learning = new List<(Card, StandardSessionCardKind)>();
        var completed = new List<(Guid, StandardSessionCardKind)>();
        foreach (StoredStandardSessionCard entry in stored.Cards)
        {
            if (!cards.TryGetValue(entry.CardId, out Card? card))
                continue;

            switch (entry.Status)
            {
                case StandardSessionCardStatus.Pending when entry.Kind == StandardSessionCardKind.Review:
                    pendingReview.Add(card);
                    break;
                case StandardSessionCardStatus.Pending:
                    pendingUntouched.Add(card);
                    break;
                case StandardSessionCardStatus.Learning:
                    learning.Add((card, entry.Kind));
                    break;
                default:
                    completed.Add((card.Id, entry.Kind));
                    break;
            }
        }

        return StandardModeSession.Restore(stored.CreatedAt, pendingReview, pendingUntouched, learning, completed);
    }

    private static DateOnly GetSessionDate(DateTimeOffset timestamp)
    {
        return LocalDay.GetDate(timestamp);
    }

    private StandardModeSession CreateLearningSession(DateTimeOffset createdAt)
    {
        var collection = _collectionService.LoadCollection();
        var unlockedDecks = FindUnlockedDecks(collection);
        DateTimeOffset sessionDayEndUtc = LocalDay.GetEndUtc(createdAt, _timeProvider.LocalTimeZone);

        var pickedReviewCards = new List<Card>();
        var pickedUntouchedCards = new List<Card>();
        int maxCardsPerSession = _options.Debug ? DebugMaxCardsPerSession : DefaultMaxCardsPerSession;

        PickCards(pickedReviewCards, pickedUntouchedCards, unlockedDecks, sessionDayEndUtc, maxCardsPerSession);
        while (pickedUntouchedCards.Count < _maxUntouchedCardsPerSession
               && pickedReviewCards.Count + pickedUntouchedCards.Count < maxCardsPerSession)
        {
            var deck = _collectionService.UnlockNextDeck(collection);
            if (deck is null) break;

            PickCards(pickedReviewCards, pickedUntouchedCards, [deck], sessionDayEndUtc, maxCardsPerSession);
        }

        return new StandardModeSession(pickedReviewCards, pickedUntouchedCards, createdAt);
    }

    private void PickCards(
        List<Card> pickedReviewCards,
        List<Card> pickedUntouchedCards,
        Deck[] decks,
        DateTimeOffset sessionDayEndUtc,
        int maxCardsPerSession)
    {
        if (decks.Length == 0) return;

        var pickedIds = new HashSet<Guid>(pickedReviewCards.Select(card => card.Id));
        foreach (var card in pickedUntouchedCards) pickedIds.Add(card.Id);

        var reviewCards = FindReviewCards(decks, sessionDayEndUtc)
            .Where(card => pickedIds.Add(card.Id))
            .ToArray();
        var untouchedCards = FindUntouchedCards(decks)
            .Where(card => pickedIds.Add(card.Id))
            .ToArray();

        var cardsLeftToPick = maxCardsPerSession - pickedReviewCards.Count - pickedUntouchedCards.Count;

        for (var i = 0; i < reviewCards.Length && cardsLeftToPick > 0; i++)
        {
            pickedReviewCards.Add(reviewCards[i]);
            cardsLeftToPick--;
        }

        for (var i = 0;
             i < untouchedCards.Length && cardsLeftToPick > 0 &&
             pickedUntouchedCards.Count < _maxUntouchedCardsPerSession;
             i++)
        {
            pickedUntouchedCards.Add(untouchedCards[i]);
            cardsLeftToPick--;
        }
    }

    private static Card[] FindUntouchedCards(Deck[] decks)
    {
        return decks
            .SelectMany(deck => deck.Cards)
            .Where(card => card.Progress.State == ProgressState.UNTOUCHED)
            .ToArray();
    }

    private Card[] FindReviewCards(Deck[] decks, DateTimeOffset sessionDayEndUtc)
    {
        return decks
            .SelectMany(deck => deck.Cards)
            .Where(card => card.Progress.State != ProgressState.UNTOUCHED && card.DueUtc < sessionDayEndUtc)
            .OrderBy(card => card.DueUtc)
            .ToArray();
    }

    private static Deck[] FindUnlockedDecks(Collection collection)
    {
        return collection.Decks.Where(deck => deck.State == DeckState.UNLOCKED).ToArray();
    }
}
