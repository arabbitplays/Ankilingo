using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Decks;

/// <summary>
///     Decks as seen by the logged-in account: shared deck data with the account's own
///     <see cref="DeckState" />. Writing a deck with <see cref="Upsert" /> also stores its state for
///     that account; other accounts keep theirs.
/// </summary>
public interface IDeckStore
{
    Deck? Read(Guid id);

    Deck[] ReadAll();

    /// <summary>Returns all decks that belong to the given collection.</summary>
    Deck[] ReadByCollection(Guid collectionId);

    /// <summary>
    ///     Saves the deck and moves every note in <see cref="Deck.Notes" /> into it. Notes are never
    ///     unlinked: a note leaves a deck only by moving to another or by being deleted.
    /// </summary>
    void Upsert(Deck deck);

    /// <summary>Locks or unlocks a deck for the logged-in account only, without touching its notes.</summary>
    void SetState(Guid deckId, DeckState state);

    /// <summary>Deletes the deck together with its notes and their cards.</summary>
    void Delete(Guid id);

    /// <summary>Updates a deck's stored name without touching its notes.</summary>
    void Rename(Guid deckId, string name);

    /// <summary>Creates the deck row if it does not exist without touching its notes.</summary>
    void EnsureDeck(Deck deck);

    /// <summary>Moves a stored note, with its cards, to another deck.</summary>
    void MoveNote(Guid noteId, Guid deckId);

    /// <summary>Returns the id of the deck the note belongs to, or null for an unknown note.</summary>
    Guid? ReadDeckIdForNote(Guid noteId);

    /// <summary>Returns the ids of all notes in the given deck.</summary>
    IReadOnlyList<Guid> ReadNoteIdsForDeck(Guid deckId);
}
