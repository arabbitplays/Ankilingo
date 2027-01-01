using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Notes;

namespace Ankilingo.Models.Collections;

public class CollectionService
{
    private readonly ICardStore _cardStore;
    private readonly ICollectionStore _collectionStore;
    private readonly IDeckStore _deckStore;
    private readonly EventMessageQueue _eventQueue;
    private readonly INoteStore _noteStore;
    private Guid? _currentCollectionId;

    public CollectionService(
        IDeckStore deckStore,
        ICardStore cardStore,
        INoteStore noteStore,
        ICollectionStore collectionStore,
        EventMessageQueue eventQueue)
    {
        _deckStore = deckStore ?? throw new ArgumentNullException(nameof(deckStore));
        _cardStore = cardStore ?? throw new ArgumentNullException(nameof(cardStore));
        _noteStore = noteStore ?? throw new ArgumentNullException(nameof(noteStore));
        _collectionStore = collectionStore ?? throw new ArgumentNullException(nameof(collectionStore));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
    }

    /// <summary>The collection currently used by decks, study sessions and highscores.</summary>
    public Guid CurrentCollectionId => _currentCollectionId ??= EnsureCurrentCollection().Id;

    public void SetCurrentCollection(Guid collectionId)
    {
        if (collectionId == Guid.Empty)
            throw new ArgumentException("Collection id cannot be empty.", nameof(collectionId));
        if (_collectionStore.Read(collectionId) is null)
            throw new InvalidOperationException($"Collection {collectionId} does not exist.");

        _currentCollectionId = collectionId;
    }

    public IReadOnlyList<Collection> GetCollections() => _collectionStore.ReadAll();

    public Collection? GetCollection(Guid collectionId) => _collectionStore.Read(collectionId);

    public Collection CreateCollection(string name)
    {
        Collection collection = Collection.Create(name);
        _collectionStore.Upsert(collection);
        return collection;
    }

    /// <summary>
    ///     Decks of the current collection without their notes and cards, in one query. For
    ///     callers that only need deck names, ids or state; use <see cref="LoadCollection()" />
    ///     when cards are needed, since <see cref="Deck.Cards" /> is empty here.
    /// </summary>
    public IReadOnlyList<Deck> GetDecks() => _deckStore.ReadByCollection(CurrentCollectionId);

    public Collection LoadCollection() => LoadCollection(CurrentCollectionId);

    public Collection LoadCollection(Guid collectionId)
    {
        if (collectionId == Guid.Empty)
            throw new ArgumentException("Collection id cannot be empty.", nameof(collectionId));

        Collection collection = _collectionStore.Read(collectionId)
            ?? new Collection(
                collectionId,
                collectionId == Collection.DefaultId ? Collection.DefaultName : "Collection");
        collection.Clear();

        var decks = _deckStore.ReadByCollection(collectionId);
        foreach (var deck in decks)
        {
            deck.SetNotes(LoadNotesForDeck(deck.Id));
            collection.AddDeck(deck);
        }

        return collection;
    }

    private Collection EnsureCurrentCollection()
    {
        Collection? collection = _collectionStore.Read(Collection.DefaultId)
            ?? _collectionStore.ReadAll()
                .OrderBy(candidate => candidate.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(candidate => candidate.Id)
                .FirstOrDefault();
        if (collection is not null)
            return collection;

        collection = new Collection();
        _collectionStore.Upsert(collection);
        return collection;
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
        _eventQueue.Publish(new DeckUpdated(deck));
        return deck;
    }
}
