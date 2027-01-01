using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Ankilingo.Models.Accounts;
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
    private readonly IUnitOfWork _unitOfWork;
    private readonly AccountContext _accountContext;
    private readonly ISelectedCollectionStore _selectedCollectionStore;
    private Guid? _currentCollectionId;

    public CollectionService(
        IDeckStore deckStore,
        ICardStore cardStore,
        INoteStore noteStore,
        ICollectionStore collectionStore,
        EventMessageQueue eventQueue,
        IUnitOfWork unitOfWork,
        ISelectedCollectionStore selectedCollectionStore,
        AccountContext accountContext)
    {
        _selectedCollectionStore = selectedCollectionStore
            ?? throw new ArgumentNullException(nameof(selectedCollectionStore));
        _accountContext = accountContext ?? throw new ArgumentNullException(nameof(accountContext));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _deckStore = deckStore ?? throw new ArgumentNullException(nameof(deckStore));
        _cardStore = cardStore ?? throw new ArgumentNullException(nameof(cardStore));
        _noteStore = noteStore ?? throw new ArgumentNullException(nameof(noteStore));
        _collectionStore = collectionStore ?? throw new ArgumentNullException(nameof(collectionStore));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
    }

    /// <summary>
    ///     The collection currently used by decks, study sessions and highscores: the one the
    ///     account last switched to, or the default collection.
    /// </summary>
    public Guid CurrentCollectionId => _currentCollectionId ??= EnsureCurrentCollection().Id;

    /// <summary>
    ///     Raised with the new collection id after <see cref="CurrentCollectionId" /> changes, so
    ///     services that cache collection state, such as today's study session, can drop it.
    /// </summary>
    public event Action<Guid>? CurrentCollectionChanged;

    public void SetCurrentCollection(Guid collectionId)
    {
        if (collectionId == Guid.Empty)
            throw new ArgumentException("Collection id cannot be empty.", nameof(collectionId));
        if (_collectionStore.Read(collectionId) is null)
            throw new InvalidOperationException($"Collection {collectionId} does not exist.");

        if (_currentCollectionId == collectionId)
            return;

        _currentCollectionId = collectionId;
        _selectedCollectionStore.Save(_accountContext.AccountId, collectionId);
        CurrentCollectionChanged?.Invoke(collectionId);
    }

    /// <summary>All collections, sorted by name. Creates the default collection when there is none.</summary>
    public IReadOnlyList<Collection> GetCollections()
    {
        _ = CurrentCollectionId;
        return _collectionStore.ReadAll()
            .OrderBy(collection => collection.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(collection => collection.Id)
            .ToArray();
    }

    public Collection? GetCollection(Guid collectionId) => _collectionStore.Read(collectionId);

    public Collection CreateCollection(string name)
    {
        if (!TryCreateCollection(name, out Collection? collection, out string? error))
            throw new ArgumentException(error, nameof(name));
        return collection;
    }

    /// <summary>Creates a collection. Returns false with a user-facing error when the name is empty or taken.</summary>
    public bool TryCreateCollection(
        string name,
        [NotNullWhen(true)] out Collection? collection,
        [NotNullWhen(false)] out string? error)
    {
        collection = null;
        // Resolve the current collection first, so that when none is stored yet it becomes the
        // default rather than the new collection.
        _ = CurrentCollectionId;
        if (!TryValidateName(name, exceptId: null, out error))
            return false;

        collection = Collection.Create(name);
        _collectionStore.Upsert(collection);
        return true;
    }

    /// <summary>Renames a collection. Returns false with a user-facing error when the name is empty or taken.</summary>
    public bool TryRenameCollection(Guid collectionId, string name, [NotNullWhen(false)] out string? error)
    {
        Collection? collection = _collectionStore.Read(collectionId);
        if (collection is null)
        {
            error = "Collection no longer exists.";
            return false;
        }

        if (!TryValidateName(name, collectionId, out error))
            return false;

        collection.SetName(name);
        _collectionStore.Upsert(collection);
        return true;
    }

    /// <summary>
    ///     Deletes a collection with all its decks and their notes and cards.
    ///     The last collection cannot be deleted. Deleting the current collection switches to another
    ///     one once the deletion is committed, before the deletion events are published, so nothing
    ///     reacts to them on behalf of the deleted collection. Highscores, study sessions and Anki
    ///     import ids of the collection go with it.
    /// </summary>
    public bool TryDeleteCollection(Guid collectionId, [NotNullWhen(false)] out string? error)
    {
        if (_collectionStore.Read(collectionId) is null)
        {
            error = "Collection no longer exists.";
            return false;
        }

        Collection? fallback = GetCollections().FirstOrDefault(candidate => candidate.Id != collectionId);
        if (fallback is null)
        {
            error = "The last collection cannot be deleted.";
            return false;
        }

        bool deletesCurrent = CurrentCollectionId == collectionId;
        var deletions = new List<(Guid DeckId, DeckDeletionResult Result)>();
        _unitOfWork.Run(() =>
        {
            // Deleting the collection takes its decks, notes and cards along; read their ids
            // first so the deletion events can report them.
            foreach (Deck deck in _deckStore.ReadByCollection(collectionId))
            {
                Guid[] noteIds = _deckStore.ReadNoteIdsForDeck(deck.Id).ToArray();
                Guid[] cardIds = noteIds.Length == 0
                    ? []
                    : _cardStore.ReadAllFromDeck(deck.Id).Select(card => card.Id).ToArray();
                deletions.Add((deck.Id, new DeckDeletionResult(cardIds, noteIds)));
            }

            _collectionStore.Delete(collectionId);
        });

        if (deletesCurrent)
            SetCurrentCollection(fallback.Id);

        foreach ((Guid deckId, DeckDeletionResult result) in deletions)
            _eventQueue.Publish(new DeckDeleted(deckId, result));

        error = null;
        return true;
    }

    private bool TryValidateName(string? name, Guid? exceptId, [NotNullWhen(false)] out string? error)
    {
        string trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            error = "Collection name cannot be empty.";
            return false;
        }

        bool taken = _collectionStore.ReadAll().Any(existing =>
            existing.Id != exceptId &&
            string.Equals(existing.Name, trimmed, StringComparison.OrdinalIgnoreCase));
        if (taken)
        {
            error = "A collection with that name already exists.";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>
    ///     Decks of the current collection without their notes and cards, in one query. For
    ///     callers that only need deck names, ids or state; use <see cref="LoadCollection()" />
    ///     when cards are needed, since <see cref="Deck.Cards" /> is empty here.
    /// </summary>
    public IReadOnlyList<Deck> GetDecks() => GetDecks(CurrentCollectionId);

    /// <summary>Decks of <paramref name="collectionId" /> without their notes and cards.</summary>
    public IReadOnlyList<Deck> GetDecks(Guid collectionId) => _deckStore.ReadByCollection(collectionId);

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
            DeckContentLoader.Load(deck, _noteStore, _cardStore);
            collection.AddDeck(deck);
        }

        return collection;
    }

    private Collection EnsureCurrentCollection()
    {
        Collection? collection =
            (_selectedCollectionStore.Read(_accountContext.AccountId) is { } selectedId
                ? _collectionStore.Read(selectedId)
                : null)
            ?? _collectionStore.Read(Collection.DefaultId)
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

    public Deck? UnlockNextDeck(Collection collection)
    {
        var deck = collection.Decks.FirstOrDefault(deck => deck.State == DeckState.LOCKED);
        if (deck is null) return null;

        deck.Unlock();
        _deckStore.SetState(deck.Id, DeckState.UNLOCKED);
        _eventQueue.Publish(new DeckUpdated(deck));
        return deck;
    }
}
