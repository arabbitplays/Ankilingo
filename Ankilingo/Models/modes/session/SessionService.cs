using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.events;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using NLog;

namespace Ankilingo.Models.session;

public class SessionService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    public const int DayStartHour = LocalDay.StartHour;
    private readonly AccountService? _accountService;
    private readonly CardService _cardService;

    private readonly CollectionService _collectionService;
    private readonly int _maxCardsPerSession = 100;
    private readonly EventMessageQueue? _eventQueue;
    private readonly SessionRewardService? _sessionRewardService;

    private readonly int _maxUntouchedCardsPerSession = 20;
    private readonly ProgressService _progressService;
    private readonly TimeProvider _timeProvider;
    private SessionRunner? _currentRunner;
    private LearningSession? _currentSession;

    public SessionService(
        CollectionService collectionService,
        ProgressService progressService,
        CardService cardService,
        TimeProvider? timeProvider = null,
        AccountService? accountService = null,
        EventMessageQueue? eventQueue = null,
        SessionRewardService? sessionRewardService = null)
    {
        _progressService = progressService;
        _cardService = cardService;
        _collectionService = collectionService;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _accountService = accountService;
        _eventQueue = eventQueue;
        _sessionRewardService = sessionRewardService
                                ?? (accountService is not null
                                    ? new SessionRewardService(accountService)
                                    : null);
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

    public void UpdateCardsForNote(Note note) => _currentRunner?.UpdateCardsForNote(note);

    public void RemoveNote(Guid noteId) => _currentRunner?.RemoveNote(noteId);

    public SessionRunner CreateSessionRunner()
    {
        var now = _timeProvider.GetLocalNow();
        var currentDate = GetSessionDate(now);

        if (_currentRunner is not null && _currentSession?.CreatedDate == currentDate) return _currentRunner;

        var session = CreateLearningSession(now);
        _currentSession = session;
        _currentRunner = new SessionRunner(
            session,
            _progressService,
            _cardService,
            _timeProvider,
            eventQueue: _eventQueue,
            onFinish: _sessionRewardService is null
                ? null
                : () => _sessionRewardService.AwardStandardSessionCompletion());
        Logger.Info(
            "Learning session started for {0}: {1} review cards and {2} untouched cards.",
            session.CreatedDate,
            session.InitialReviewCount,
            session.InitialUntouchedCount);
        return _currentRunner;
    }

    private static DateOnly GetSessionDate(DateTimeOffset timestamp)
    {
        return LocalDay.GetDate(timestamp);
    }

    private LearningSession CreateLearningSession(DateTimeOffset createdAt)
    {
        var collection = _collectionService.LoadCollection();
        var unlockedDecks = FindUnlockedDecks(collection);
        DateTimeOffset sessionDayEndUtc = LocalDay.GetEndUtc(createdAt, _timeProvider.LocalTimeZone);

        var pickedReviewCards = new List<Card>();
        var pickedUntouchedCards = new List<Card>();

        PickCards(pickedReviewCards, pickedUntouchedCards, unlockedDecks, sessionDayEndUtc);
        while (pickedUntouchedCards.Count < _maxUntouchedCardsPerSession
               && pickedReviewCards.Count + pickedUntouchedCards.Count < _maxCardsPerSession)
        {
            var deck = _collectionService.UnlockNextDeck(collection);
            if (deck is null) break;

            PickCards(pickedReviewCards, pickedUntouchedCards, [deck], sessionDayEndUtc);
        }

        return new LearningSession(pickedReviewCards, pickedUntouchedCards, createdAt);
    }

    private void PickCards(
        List<Card> pickedReviewCards,
        List<Card> pickedUntouchedCards,
        Deck[] decks,
        DateTimeOffset sessionDayEndUtc)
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

        var cardsLeftToPick = _maxCardsPerSession - pickedReviewCards.Count - pickedUntouchedCards.Count;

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
