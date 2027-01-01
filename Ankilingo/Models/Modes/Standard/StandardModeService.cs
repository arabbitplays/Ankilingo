using System;
using System.Collections.Generic;
using System.Linq;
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
    private readonly CardService _cardService;

    private readonly CollectionService _collectionService;
    private readonly ProgramOptions _options;
    private readonly EventMessageQueue _eventQueue;
    private readonly SessionRewardService _sessionRewardService;

    private readonly int _maxUntouchedCardsPerSession = 20;
    private readonly ProgressService _progressService;
    private readonly TimeProvider _timeProvider;
    private StandardModeRunner? _currentRunner;
    private StandardModeSession? _currentSession;

    public StandardModeService(
        CollectionService collectionService,
        ProgressService progressService,
        CardService cardService,
        TimeProvider timeProvider,
        EventMessageQueue eventQueue,
        SessionRewardService sessionRewardService,
        ProgramOptions options,
        SessionRegistry sessionRegistry)
    {
        ArgumentNullException.ThrowIfNull(sessionRegistry);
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

    public bool IsCurrentSessionFinished()
    {
        if (_currentRunner is null || _currentSession is null) return false;

        var now = _timeProvider.GetLocalNow();
        return _currentSession.CreatedDate == GetSessionDate(now) && _currentRunner.IsFinished();
    }

    /// <summary>Discards the cached session so the next one reflects collection changes.</summary>
    public void InvalidateCurrentSession()
    {
        _currentRunner = null;
        _currentSession = null;
        Logger.Info("Current learning session invalidated after a collection change.");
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
    ///     Returns today's session runner, creating the session on first use. Returns null, and
    ///     caches nothing, when there is no card to study today, so a later call can still start
    ///     a session once cards are added or become due.
    /// </summary>
    public StandardModeRunner? CreateSessionRunner()
    {
        var now = _timeProvider.GetLocalNow();
        var currentDate = GetSessionDate(now);

        if (_currentRunner is not null && _currentSession?.CreatedDate == currentDate) return _currentRunner;

        var session = CreateLearningSession(now);
        if (session.InitialReviewCount + session.InitialUntouchedCount == 0)
        {
            Logger.Info("Standard session could not start: no cards to study on {0}.", session.CreatedDate);
            return null;
        }

        _currentSession = session;
        _currentRunner = new StandardModeRunner(
            session,
            _progressService,
            _cardService,
            _timeProvider,
            eventQueue: _eventQueue,
            onFinish: _sessionRewardService.AwardStandardSessionCompletion);
        Logger.Info(
            "Standard session started for {0}: {1} review cards and {2} untouched cards.",
            session.CreatedDate,
            session.InitialReviewCount,
            session.InitialUntouchedCount);
        return _currentRunner;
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
