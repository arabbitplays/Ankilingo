using System;
using System.Collections.Generic;

namespace Ankilingo.Models.collection;

public interface IDeckStore
{
    Deck[] ReadAll();

    /// <summary>Returns all decks that belong to the given collection.</summary>
    Deck[] ReadByCollection(Guid collectionId) =>
        System.Linq.Enumerable.ToArray(
            System.Linq.Enumerable.Where(ReadAll(), deck => deck.CollectionId == collectionId));

    Deck[] ReadAll(Guid collectionId) => ReadByCollection(collectionId);

    void Upsert(Deck deck);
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
