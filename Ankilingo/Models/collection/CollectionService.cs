using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.events;
using Ankilingo.Models.notes;

namespace Ankilingo.Models.collection;

public class CollectionService
{
    private readonly ICardStore _cardStore;
    private readonly Collection _collection = new();
    private readonly IDeckStore _deckStore;
    private readonly EventMessageQueue? _eventQueue;
    private readonly INoteStore _noteStore;

    public CollectionService(
        IDeckStore deckStore,
        ICardStore cardStore,
        EventMessageQueue? eventQueue = null)
    {
        _deckStore = deckStore;
        _cardStore = cardStore;
        _noteStore = deckStore as INoteStore ?? cardStore as INoteStore
            ?? throw new ArgumentException("An INoteStore is required to load decks.", nameof(cardStore));
        _eventQueue = eventQueue;
    }

    public CollectionService(
        IDeckStore deckStore,
        ICardStore cardStore,
        INoteStore noteStore,
        EventMessageQueue? eventQueue = null)
    {
        _deckStore = deckStore;
        _cardStore = cardStore;
        _noteStore = noteStore;
        _eventQueue = eventQueue;
    }

    public Collection LoadCollection()
    {
        _collection.Clear();
        var decks = _deckStore.ReadAll();
        foreach (var deck in decks)
        {
            deck.SetNotes(LoadNotesForDeck(deck.Id));
            _collection.AddDeck(deck);
        }

        return _collection;
    }

    private IEnumerable<Note> LoadNotesForDeck(Guid deckId)
    {
        var notes = new List<Note>();
        foreach (Guid noteId in _deckStore.ReadNoteIdsForDeck(deckId))
        {
            Note? note = _noteStore.Read(noteId);
            if (note is null)
                continue;

            note.SetCards(_cardStore.ReadAllFromNote(noteId));
            notes.Add(note);
        }

        return notes;
    }

    public Deck? UnlockNextDeck(Collection collection)
    {
        var deck = collection.Decks.FirstOrDefault(deck => deck.State == DeckState.LOCKED);
        if (deck is null) return null;

        deck.Unlock();
        _deckStore.Upsert(deck);
        _eventQueue?.Publish(new DeckUpdated(deck));
        return deck;
    }
}
