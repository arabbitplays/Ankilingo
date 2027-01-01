using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Notes;

namespace Ankilingo.Models.Decks;

/// <summary>Deletes a deck and the notes only it held, with their cards. Run it inside a unit of work.</summary>
public static class DeckDeleter
{
    public static DeckDeletionResult Delete(
        Guid deckId,
        IDeckStore deckStore,
        INoteStore noteStore,
        ICardStore cardStore)
    {
        Guid[] noteIds = deckStore.ReadNoteIdsForDeck(deckId).ToArray();
        var removedCardIds = new List<Guid>();
        var removedNoteIds = new List<Guid>();

        deckStore.Delete(deckId);
        foreach (Guid noteId in noteIds)
        {
            if (deckStore.ReadDeckIdsForNote(noteId).Count > 0)
                continue;

            foreach (Card card in cardStore.ReadAllFromNote(noteId))
            {
                cardStore.Delete(card.Id);
                removedCardIds.Add(card.Id);
            }

            noteStore.Delete(noteId);
            removedNoteIds.Add(noteId);
        }

        return new DeckDeletionResult(removedCardIds, removedNoteIds);
    }
}
