using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;

namespace Ankilingo.Models.Modes.Session;

/// <summary>
///     Subscribes once to the application event queue, unpacks persisted card/note/deck
///     mutations into individual card deletions and edits, and applies them to every
///     registered mode synchronizer. After all synchronizers have run,
///     <see cref="SessionsUpdated" /> notifies the view layer so live game views can
///     reload their currently shown card.
/// </summary>
public sealed class SessionUpdater
{
    private readonly CollectionService _collectionService;
    private readonly SessionRegistry _registry;
    private static readonly Type[] RelevantEventTypes =
    [
        typeof(NoteCreated),
        typeof(NoteEdited),
        typeof(NoteDeleted),
        typeof(NoteMoved),
        typeof(DeckCreated),
        typeof(DeckRenamed),
        typeof(DeckDeleted),
        typeof(DeckUpdated),
        typeof(CollectionImported)
    ];

    public SessionUpdater(
        EventMessageQueue eventQueue,
        SessionRegistry registry,
        CollectionService collectionService)
    {
        ArgumentNullException.ThrowIfNull(eventQueue);
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        eventQueue.Subscribe(HandleEvent, RelevantEventTypes);
    }

    /// <summary>Raised after persisted domain changes have been applied to all synchronizers.</summary>
    public event Action? SessionsUpdated;

    private void HandleEvent(EventMessage message)
    {
        if (message is null || Array.IndexOf(RelevantEventTypes, message.GetType()) < 0)
            return;

        switch (message)
        {
            case NoteEdited edited:
                DeleteCards(edited.Result.RemovedCardIds);
                EditCards(edited.Result.UpdatedCards);
                break;
            case NoteDeleted deleted:
                DeleteCards(deleted.CardIds);
                break;
            case NoteMoved moved:
                DeleteCards(FindMovedCardsToRemove(moved));
                break;
            case DeckDeleted deckDeleted:
                DeleteCards(deckDeleted.Result.RemovedCardIds);
                break;
            case DeckUpdated deckUpdated when deckUpdated.Deck.State == DeckState.LOCKED:
                DeleteCards(deckUpdated.Deck.Cards.Select(card => card.Id));
                break;
            case CollectionImported imported:
                DeleteCards(imported.RemovedCardIds);
                EditCards(imported.UpdatedCards);
                break;
        }

        SessionsUpdated?.Invoke();
    }

    private void DeleteCards(IEnumerable<Guid> cardIds)
    {
        Guid[] deleted = cardIds.ToArray();
        if (deleted.Length == 0)
            return;

        foreach (ISessionSynchronizer synchronizer in _registry.Snapshot())
            foreach (Guid cardId in deleted)
                synchronizer.DeleteCard(cardId);
    }

    private void EditCards(IEnumerable<Card> cards)
    {
        Card[] edited = cards.ToArray();
        if (edited.Length == 0)
            return;

        foreach (ISessionSynchronizer synchronizer in _registry.Snapshot())
            foreach (Card card in edited)
                synchronizer.EditCard(card);
    }

    private IReadOnlyList<Guid> FindMovedCardsToRemove(NoteMoved moved)
    {
        // Only deck states are needed, so the decks are read without their notes and cards.
        HashSet<Guid> unlockedDeckIds = _collectionService.GetDecks()
            .Where(deck => deck.State == DeckState.UNLOCKED)
            .Select(deck => deck.Id)
            .ToHashSet();
        bool targetUnlocked = unlockedDeckIds.Contains(moved.TargetDeckId);
        if (targetUnlocked)
            return Array.Empty<Guid>();

        // Cards already coming from a locked deck are allowed to stay when moved to
        // another locked deck; only moving out of an unlocked deck removes them.
        bool sourceWasUnlocked = moved.SourceDeckIds.Any(unlockedDeckIds.Contains);
        return sourceWasUnlocked ? moved.CardIds : Array.Empty<Guid>();
    }
}
