using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Decks;

/// <summary>
///     Stores the account-independent part of decks: name and collection. Decks read
///     here are always <see cref="DeckState.LOCKED" />, and a deck's state is never written: use
///     the account-scoped <see cref="IDeckStore" /> for decks with the logged-in account's state.
/// </summary>
public interface ISharedDeckStore
{
    Deck? Read(Guid id);
    Deck[] ReadAll();
    Deck[] ReadByCollection(Guid collectionId);
    /// <summary>
    ///     Saves the deck and moves every note in <see cref="Deck.Notes" /> into it. Notes are never
    ///     unlinked: a note leaves a deck only by moving to another or by being deleted.
    /// </summary>
    void Upsert(Deck deck);
    void Delete(Guid id);
    void Rename(Guid deckId, string name);
    void EnsureDeck(Deck deck);
    void MoveNote(Guid noteId, Guid deckId);
    Guid? ReadDeckIdForNote(Guid noteId);
    IReadOnlyList<Guid> ReadNoteIdsForDeck(Guid deckId);
}
