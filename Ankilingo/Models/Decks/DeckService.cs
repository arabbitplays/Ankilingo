using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Notes;

namespace Ankilingo.Models.Decks;

public class DeckService
{
    private readonly ICardStore _cardStore;
    private readonly CollectionService _collectionService;
    private readonly IDeckStore _deckStore;
    private readonly EventMessageQueue _eventQueue;
    private readonly INoteStore _noteStore;
    private readonly IUnitOfWork _unitOfWork;

    public DeckService(
        ICardStore cardStore,
        IDeckStore deckStore,
        INoteStore noteStore,
        EventMessageQueue eventQueue,
        CollectionService collectionService,
        IUnitOfWork unitOfWork)
    {
        _cardStore = cardStore ?? throw new ArgumentNullException(nameof(cardStore));
        _deckStore = deckStore ?? throw new ArgumentNullException(nameof(deckStore));
        _noteStore = noteStore ?? throw new ArgumentNullException(nameof(noteStore));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public Deck CreateDeck(string name) => CreateDeck(name, _collectionService.CurrentCollectionId);

    public Deck CreateDeck(string name, Guid collectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (collectionId == Guid.Empty)
            throw new ArgumentException("Collection id cannot be empty.", nameof(collectionId));

        string trimmedName = name.Trim();
        Deck deck = Deck.Create(trimmedName, collectionId);
        // User-created decks start unlocked so their notes can be studied immediately.
        deck.Unlock();
        _deckStore.EnsureDeck(deck);
        _eventQueue.Publish(new DeckCreated(deck));
        return deck;
    }

    /// <summary>
    ///     Deletes a deck. Notes owned only by that deck are removed together with all
    ///     their cards. Returns the removed ids so active sessions can be kept in sync.
    /// </summary>
    public DeckDeletionResult DeleteDeck(Guid deckId)
    {
        Guid[] noteIdsInDeck = _deckStore.ReadNoteIdsForDeck(deckId).ToArray();
        var removedCardIds = new List<Guid>();
        var removedNoteIds = new List<Guid>();

        _unitOfWork.Run(() =>
        {
            _deckStore.Delete(deckId);
            foreach (Guid noteId in noteIdsInDeck)
            {
                if (_deckStore.ReadDeckIdsForNote(noteId).Count > 0)
                    continue;

                foreach (Card card in _cardStore.ReadAllFromNote(noteId))
                {
                    _cardStore.Delete(card.Id);
                    removedCardIds.Add(card.Id);
                }

                _noteStore.Delete(noteId);
                removedNoteIds.Add(noteId);
            }
        });

        var result = new DeckDeletionResult(removedCardIds, removedNoteIds);
        _eventQueue.Publish(new DeckDeleted(deckId, result));
        return result;
    }

    /// <summary>
    ///     Renames a deck and moves any subdecks along with it. Returns false with a
    ///     user-facing error when the new name is empty or collides with another deck.
    /// </summary>
    public bool TryRenameDeck(Guid deckId, string newFullName, out string? error)
    {
        error = null;
        Deck? deck = _deckStore.ReadAll().FirstOrDefault(candidate => candidate.Id == deckId);
        if (deck is null)
        {
            error = "Deck no longer exists.";
            return false;
        }

        Deck[] decks = _deckStore.ReadByCollection(deck.CollectionId);
        string normalizedNewName = NormalizeDeckName(newFullName);
        if (normalizedNewName.Length == 0)
        {
            error = "Deck name cannot be empty.";
            return false;
        }

        string oldPath = NormalizeDeckName(deck.Name);
        if (normalizedNewName.StartsWith(oldPath + DeckHierarchy.Separator, StringComparison.Ordinal))
        {
            error = "A deck cannot be moved inside itself.";
            return false;
        }

        var updates = new List<(Deck Deck, string NewName)>();
        foreach (Deck candidate in decks)
        {
            string candidatePath = NormalizeDeckName(candidate.Name);
            if (candidate.Id == deckId)
            {
                updates.Add((candidate, normalizedNewName));
            }
            else if (candidatePath.StartsWith(oldPath + DeckHierarchy.Separator, StringComparison.Ordinal))
            {
                updates.Add((candidate, normalizedNewName + candidatePath[oldPath.Length..]));
            }
        }

        HashSet<Guid> updatingIds = updates.Select(update => update.Deck.Id).ToHashSet();
        var usedNames = new HashSet<string>(
            decks.Where(candidate => !updatingIds.Contains(candidate.Id))
                .Select(candidate => NormalizeDeckName(candidate.Name)),
            StringComparer.OrdinalIgnoreCase);

        foreach ((Deck _, string newName) in updates)
        {
            if (!usedNames.Add(newName))
            {
                error = "A deck with that name already exists.";
                return false;
            }
        }

        _unitOfWork.Run(() =>
        {
            foreach ((Deck candidate, string newName) in updates)
                _deckStore.Rename(candidate.Id, newName);
        });
        foreach ((Deck candidate, string newName) in updates)
            candidate.SetName(newName);

        _eventQueue.Publish(new DeckRenamed(
            updates.Select(update => update.Deck.Id).ToArray(),
            oldPath,
            normalizedNewName));
        return true;
    }

    private static string NormalizeDeckName(string? name)
    {
        return string.Join(DeckHierarchy.Separator, DeckHierarchy.GetSegments(name));
    }

}