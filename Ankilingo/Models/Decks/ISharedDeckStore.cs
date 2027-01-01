using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Decks;

/// <summary>
///     Stores the account-independent part of decks: name, collection and note links. Decks read
///     here are always <see cref="DeckState.LOCKED" />, and a deck's state is never written: use
///     the account-scoped <see cref="IDeckStore" /> for decks with the logged-in account's state.
/// </summary>
public interface ISharedDeckStore
{
    Deck? Read(Guid id);
    Deck[] ReadAll();
    Deck[] ReadByCollection(Guid collectionId);
    void Upsert(Deck deck);
    void Delete(Guid id);
    void Rename(Guid deckId, string name);
    void EnsureDeck(Deck deck);
    void AddNoteToDeck(Guid deckId, Guid noteId);
    void RemoveNoteFromDeck(Guid deckId, Guid noteId);
    IReadOnlyList<Guid> ReadDeckIdsForNote(Guid noteId);
    IReadOnlyList<Guid> ReadNoteIdsForDeck(Guid deckId);
}
