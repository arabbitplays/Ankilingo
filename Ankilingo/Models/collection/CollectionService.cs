using System.Linq;
using Ankilingo.Models.backlog;
using Ankilingo.Models.decks;

namespace Ankilingo.Models.collection;

public class CollectionService
{
    private readonly Collection _collection = new();
    private readonly IDeckStore _deckStore;
    private readonly ICardStore _cardStore;

    public CollectionService(IDeckStore deckStore, ICardStore cardStore)
    {
        _deckStore = deckStore;
        _cardStore = cardStore;
    }

    public Collection LoadCollection()
    {
        _collection.Clear();
        Deck[] decks = _deckStore.ReadAll();
        foreach (var deck in decks)
        {
            deck.SetCards(_cardStore.ReadAllFromDeck(deck.Id));
            _collection.AddDeck(deck);
        }
        return _collection;
    }

    public Deck? UnlockNextDeck(Collection collection)
    {
        Deck? deck = collection.Decks.FirstOrDefault(deck => deck.State == DeckState.LOCKED);
        if (deck is null)
        {
            return null;
        }

        deck.Unlock();
        _deckStore.Upsert(deck);
        return deck;
    }

}
