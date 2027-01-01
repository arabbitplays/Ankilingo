using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Notes;

public interface INoteStore
{
    Note? Read(Guid id);

    /// <summary>Returns the notes of the given deck, without their cards.</summary>
    IReadOnlyList<Note> ReadAllFromDeck(Guid deckId);

    /// <summary>
    ///     Saves the note's content and puts it in the given deck, which must exist. Every note
    ///     belongs to exactly one deck and is deleted with it.
    /// </summary>
    void Upsert(Note note, Guid deckId);

    /// <summary>Saves the content of a stored note, leaving its deck as it is. Does nothing for an unknown note.</summary>
    void Update(Note note);
    void Delete(Guid id);
}