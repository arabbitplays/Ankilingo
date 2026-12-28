using System.Linq;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using NLog;

namespace Ankilingo.Models.collection;

public class CollectionService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly ICardStore _cardStore;
    private readonly Collection _collection = new();
    private readonly IDeckStore _deckStore;

    public CollectionService(IDeckStore deckStore, ICardStore cardStore)
    {
        _deckStore = deckStore;
        _cardStore = cardStore;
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
        Logger.Info("Deck unlocked: {0} ({1}).", deck.Name, deck.Id);
        return deck;
    }
}
