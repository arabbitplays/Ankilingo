using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Notes;

namespace Ankilingo.Models.Decks;

/// <summary>
///     Fills a deck with its notes and their cards using a fixed number of queries per deck
///     (notes, card content, card progress) instead of several per note.
/// </summary>
public static class DeckContentLoader
{
    public static void Load(Deck deck, INoteStore noteStore, ICardStore cardStore)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(noteStore);
        ArgumentNullException.ThrowIfNull(cardStore);

        IReadOnlyList<Note> notes = noteStore.ReadAllFromDeck(deck.Id);
        if (notes.Count == 0)
        {
            deck.SetNotes(notes);
            return;
        }

        ILookup<Guid, Card> cardsByNoteId = cardStore.ReadAllFromDeck(deck.Id).ToLookup(card => card.NoteId);
        foreach (Note note in notes)
            note.SetCards(cardsByNoteId[note.Id]);

        deck.SetNotes(notes);
    }
}
