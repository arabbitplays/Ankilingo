using System.Linq;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.events;

namespace Ankilingo.Models.collection;

public class CollectionService
{
    private readonly ICardStore _cardStore;
    private readonly Collection _collection = new();
    private readonly IDeckStore _deckStore;
    private readonly EventMessageQueue? _eventQueue;

    public CollectionService(IDeckStore deckStore, ICardStore cardStore, EventMessageQueue? eventQueue = null)
    {
        _deckStore = deckStore;
        _cardStore = cardStore;
        _eventQueue = eventQueue;
    }

    public Collection LoadCollection()
    {
        _collection.Clear();
        var decks = _deckStore.ReadAll();
        foreach (var deck in decks)
        {
            deck.SetCards(_cardStore.ReadAllFromDeck(deck.Id));
            _collection.AddDeck(deck);
        }

        return _collection;
    }

    public Deck? UnlockNextDeck(Collection collection)
    {
        var deck = collection.Decks.FirstOrDefault(deck => deck.State == DeckState.LOCKED);
        if (deck is null) return null;

        deck.Unlock();
        _deckStore.Upsert(deck);
        _eventQueue?.Publish(new DeckUpdated(deck));
        return deck;
    }
}
