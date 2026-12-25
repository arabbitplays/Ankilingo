using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.backlog;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;

namespace Ankilingo.Models.session;

public class SessionService
{
    private readonly int _maxUntouchedCardsPerSession = 20;
    private readonly int _maxCardsPerSession = 100;
    
    private readonly CollectionService _collectionService;
    private readonly ProgressService _progressService;
    private readonly CardService _cardService;
    private readonly TimeProvider _timeProvider;

    public SessionService(CollectionService collectionService, TimeProvider? timeProvider = null)
    {
    }

    public SessionService(
        CollectionService collectionService,
        ProgressService progressService,
        CardService cardService,
        TimeProvider? timeProvider = null)
    {
        _progressService = progressService;
        _cardService = cardService;
        _collectionService = collectionService;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public SessionRunner CreateSessionRunner()
    {
        LearningSession session = CreateLearningSession();
        return new SessionRunner(session, _progressService, _cardService, _timeProvider);
    }

    private LearningSession CreateLearningSession()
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

        return new LearningSession(pickedReviewCards, pickedUntouchedCards);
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
