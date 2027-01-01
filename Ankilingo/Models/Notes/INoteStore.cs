using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Notes;

public interface INoteStore
{
    Note? Read(Guid id);

    /// <summary>Returns the notes linked to the given deck, without their cards.</summary>
    IReadOnlyList<Note> ReadAllFromDeck(Guid deckId);

    void Upsert(Note note);
    void Delete(Guid id);
}