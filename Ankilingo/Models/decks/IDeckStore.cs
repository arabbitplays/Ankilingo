using System;
using System.Collections.Generic;

namespace Ankilingo.Models.collection;

public interface IDeckStore
{
    Deck[] ReadAll();
    void Upsert(Deck deck);
    void Delete(Guid id);

    /// <summary>Updates a deck's stored name without touching its card links.</summary>
    void Rename(Guid deckId, string name);

    /// <summary>Creates the deck row if it does not exist without touching its card links.</summary>
    void EnsureDeck(Deck deck);

    /// <summary>Links a single card to a deck.</summary>
    void AddCardToDeck(Guid deckId, Guid cardId);

    /// <summary>Unlinks a single card from a deck.</summary>
    void RemoveCardFromDeck(Guid deckId, Guid cardId);

    /// <summary>Returns the ids of all decks that contain the given card.</summary>
    IReadOnlyList<Guid> ReadDeckIdsForCard(Guid cardId);
}
