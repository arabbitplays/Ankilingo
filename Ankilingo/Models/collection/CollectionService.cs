using Ankilingo.Models.backlog;
using Ankilingo.Models.decks;

namespace Ankilingo.Models.collection;

public class CollectionService
{
    private readonly Collection _collection;
    private readonly IDeckStore _deckStore;
    private readonly ICardStore _cardStore;

    public CollectionService(IDeckStore deckStore, ICardStore cardStore)
    {
        _deckStore = deckStore;
        _cardStore = cardStore;
    }

    public Collection LoadCollection()
    {
        Deck[] decks = _deckStore.ReadAll();
        foreach (var deck in decks)
        {
            deck.SetCards(_cardStore.ReadAllFromDeck(deck.Id));
        }
        return _collection;
    }
}
