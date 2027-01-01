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
    ///     Saves the deck and makes <see cref="Deck.Notes" /> its exact note list: notes missing
    ///     from it are unlinked. Throws for a deck whose notes were not loaded.
    /// </summary>
    void Upsert(Deck deck);

    /// <summary>Locks or unlocks a deck for the logged-in account only, without touching note links.</summary>
    void SetState(Guid deckId, DeckState state);

    void Delete(Guid id);

    /// <summary>Updates a deck's stored name without touching its note links.</summary>
    void Rename(Guid deckId, string name);

    /// <summary>Creates the deck row if it does not exist without touching its note links.</summary>
    void EnsureDeck(Deck deck);

    /// <summary>
    /// Links a note to a deck. A note can only belong to one deck, so any existing
    /// link for the note is replaced.
    /// </summary>
    void AddNoteToDeck(Guid deckId, Guid noteId);

    /// <summary>Unlinks a note from a deck.</summary>
    void RemoveNoteFromDeck(Guid deckId, Guid noteId);

    /// <summary>Returns the ids of all decks that contain the given note.</summary>
    IReadOnlyList<Guid> ReadDeckIdsForNote(Guid noteId);

    /// <summary>Returns the ids of all notes linked to the given deck.</summary>
    IReadOnlyList<Guid> ReadNoteIdsForDeck(Guid deckId);
}
