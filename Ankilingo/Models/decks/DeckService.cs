using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.events;
using Ankilingo.Models.notes;

namespace Ankilingo.Models.decks;

public class DeckService
{
    private readonly ICardStore _cardStore;
    private readonly IDeckStore _deckStore;
    private readonly EventMessageQueue? _eventQueue;
    private readonly INoteStore _noteStore;

    public DeckService(
        ICardStore cardStore,
        IDeckStore deckStore,
        INoteStore noteStore,
        EventMessageQueue? eventQueue = null)
    {
        _cardStore = cardStore;
        _deckStore = deckStore;
        _noteStore = noteStore;
        _eventQueue = eventQueue;
    }

    public Deck CreateDeck(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        string trimmedName = name.Trim();
        Deck deck = Deck.Create(trimmedName);
        // User-created decks start unlocked so their notes can be studied immediately.
        deck.Unlock();
        _deckStore.EnsureDeck(deck);
        _eventQueue?.Publish(new DeckCreated(deck));
        return deck;
    }

    /// <summary>
    ///     Deletes a deck. Cards that no longer belong to any deck are removed together
    ///     with their notes when no other cards of those notes remain. Returns the removed
    ///     ids so active sessions can be kept in sync.
    /// </summary>
    public DeckDeletionResult DeleteDeck(Guid deckId)
    {
        Card[] cardsInDeck = _cardStore.ReadAllFromDeck(deckId).ToArray();
        _deckStore.Delete(deckId);

        var removedCardIds = new List<Guid>();
        var removedNoteIds = new List<Guid>();
        var removedNotes = new HashSet<Guid>();

        foreach (Card card in cardsInDeck)
        {
            if (_deckStore.ReadDeckIdsForCard(card.Id).Count > 0)
                continue;

            _cardStore.Delete(card.Id);
            removedCardIds.Add(card.Id);

            if (_noteStore is not null &&
                _cardStore.ReadAllFromNote(card.NoteId).Count == 0 &&
                removedNotes.Add(card.NoteId))
            {
                _noteStore.Delete(card.NoteId);
                removedNoteIds.Add(card.NoteId);
            }
        }

        var result = new DeckDeletionResult(removedCardIds, removedNoteIds);
        _eventQueue?.Publish(new DeckDeleted(deckId, result));
        return result;
    }

    /// <summary>
    ///     Renames a deck and moves any subdecks along with it. Returns false with a
    ///     user-facing error when the new name is empty or collides with another deck.
    /// </summary>
    public bool TryRenameDeck(Guid deckId, string newFullName, out string? error)
    {
        error = null;
        Deck[] decks = _deckStore.ReadAll();
        Deck? deck = decks.FirstOrDefault(candidate => candidate.Id == deckId);
        if (deck is null)
        {
            error = "Deck no longer exists.";
            return false;
        }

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

        foreach ((Deck candidate, string newName) in updates)
        {
            candidate.SetName(newName);
            _deckStore.Rename(candidate.Id, newName);
        }

        _eventQueue?.Publish(new DeckRenamed(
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