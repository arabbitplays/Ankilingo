using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;

namespace Ankilingo.Models.session;

public class SessionService
{
    public const int DayStartHour = 3;

    private readonly int _maxUntouchedCardsPerSession = 20;
    private readonly int _maxCardsPerSession = 100;
    
    private readonly CollectionService _collectionService;
    private readonly ProgressService _progressService;
    private readonly CardService _cardService;
    private readonly TimeProvider _timeProvider;
    private readonly AccountService? _accountService;
    private SessionRunner? _currentRunner;
    private LearningSession? _currentSession;

    public SessionService(CollectionService collectionService, TimeProvider? timeProvider = null)
    {
    }

    public SessionService(
        CollectionService collectionService,
        ProgressService progressService,
        CardService cardService,
        TimeProvider? timeProvider = null,
        AccountService? accountService = null)
    {
        _progressService = progressService;
        _cardService = cardService;
        _collectionService = collectionService;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _accountService = accountService;
    }

    public bool IsCurrentSessionFinished()
    {
        if (_currentRunner is null || _currentSession is null)
        {
            return false;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        return _currentSession.CreatedDate == GetSessionDate(now) && _currentRunner.IsFinished();
    }

    public SessionRunner CreateSessionRunner()
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        DateOnly currentDate = GetSessionDate(now);

        if (_currentRunner is not null && _currentSession?.CreatedDate == currentDate)
        {
            return _currentRunner;
        }

        LearningSession session = CreateLearningSession(now);
        _currentSession = session;
        Action? onFinish = _accountService is null ? null : () => AwardCompletionCoins(_accountService);
        _currentRunner = new SessionRunner(session, _progressService, _cardService, _timeProvider, onFinish);
        return _currentRunner;
    }

    private static void AwardCompletionCoins(AccountService accountService)
    {
        Account? account = accountService.GetAccount();
        if (account is not null)
        {
            accountService.AddCoins(account, SessionRunner.CompletionCoinReward);
        }
    }

    private static DateOnly GetSessionDate(DateTimeOffset timestamp)
    {
        return DateOnly.FromDateTime((timestamp - TimeSpan.FromHours(DayStartHour)).DateTime);
    }

    private LearningSession CreateLearningSession(DateTimeOffset createdAt)
    {
        Collection collection = _collectionService.LoadCollection();
        Deck[] unlockedDecks = FindUnlockedDecks(collection);
        
        var pickedReviewCards = new List<Card>();
        var pickedUntouchedCards = new List<Card>();

        PickCards(pickedReviewCards, pickedUntouchedCards, unlockedDecks);
        while (pickedUntouchedCards.Count < _maxUntouchedCardsPerSession
               && (pickedReviewCards.Count + pickedUntouchedCards.Count) < _maxCardsPerSession)
        {
            Deck? deck = _collectionService.UnlockNextDeck(collection);
            if (deck is null)
            {
                break;
            }

            PickCards(pickedReviewCards, pickedUntouchedCards, [deck]);
        }

        return new LearningSession(pickedReviewCards, pickedUntouchedCards, createdAt);
    }

    private void PickCards(List<Card> pickedReviewCards, List<Card> pickedUntouchedCards, Deck[] decks)
    {
        if (decks.Length == 0)
        {
            return;
        }

        var pickedIds = new HashSet<Guid>(pickedReviewCards.Select(card => card.Id));
        foreach (Card card in pickedUntouchedCards)
        {
            pickedIds.Add(card.Id);
        }

        Card[] reviewCards = FindReviewCards(decks)
            .Where(card => pickedIds.Add(card.Id))
            .ToArray();
        Card[] untouchedCards = FindUntouchedCards(decks)
            .Where(card => pickedIds.Add(card.Id))
            .ToArray();

        int cardsLeftToPick = _maxCardsPerSession - pickedReviewCards.Count - pickedUntouchedCards.Count;

        for (int i = 0; i < reviewCards.Length && cardsLeftToPick > 0; i++)
        {
            pickedReviewCards.Add(reviewCards[i]);
            cardsLeftToPick--;
        }

        for (int i = 0; i < untouchedCards.Length && cardsLeftToPick > 0 && pickedUntouchedCards.Count < _maxUntouchedCardsPerSession; i++)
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

    private Card[] FindReviewCards(Deck[] decks)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        return decks
            .SelectMany(deck => deck.Cards)
            .Where(card => card.Progress.State != ProgressState.UNTOUCHED && card.DueUtc <= now)
            .OrderBy(card => card.DueUtc)
            .ToArray();
    }

    private static Deck[] FindUnlockedDecks(Collection collection)
    {
        return collection.Decks.Where(deck => deck.State == DeckState.UNLOCKED).ToArray();
    }
}
