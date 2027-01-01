using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Notes;
using NLog;

namespace Ankilingo.Import;

public sealed record ImportDeletionPlan(IReadOnlyList<Guid> CardIds, IReadOnlyList<Guid> NoteIds)
{
    public int CardCount => CardIds.Count;
    public int NoteCount => NoteIds.Count;
}

public sealed class ImportCommitter
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly AnkiIdMapper _idMapper;
    private readonly IDeckStore _deckStore;
    private readonly INoteStore _noteStore;
    private readonly ICardStore _cardStore;
    private readonly EventMessageQueue _eventQueue;
    private readonly IUnitOfWork _unitOfWork;

    public ImportCommitter(
        AnkiIdMapper idMapper,
        IDeckStore deckStore,
        INoteStore noteStore,
        ICardStore cardStore,
        EventMessageQueue eventQueue,
        IUnitOfWork unitOfWork)
    {
        _idMapper = idMapper ?? throw new ArgumentNullException(nameof(idMapper));
        _deckStore = deckStore ?? throw new ArgumentNullException(nameof(deckStore));
        _noteStore = noteStore ?? throw new ArgumentNullException(nameof(noteStore));
        _cardStore = cardStore ?? throw new ArgumentNullException(nameof(cardStore));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public ImportDeletionPlan PlanDeletions(Collection collection, ImportResult result)
    {
        var replacedDeckIds = result.Decks
            .Where(imported => collection.Decks.Any(existing => existing.Id == imported.Id))
            .Select(deck => deck.Id)
            .ToHashSet();
        if (replacedDeckIds.Count == 0)
            return new ImportDeletionPlan([], []);

        var importedCardIds = result.Cards.Select(card => card.Id).ToHashSet();
        var retainedCardIds = collection.Decks
            .Where(deck => !replacedDeckIds.Contains(deck.Id))
            .SelectMany(deck => deck.Cards)
            .Select(card => card.Id)
            .ToHashSet();

        Guid[] cardsToDelete = collection.Decks
            .Where(deck => replacedDeckIds.Contains(deck.Id))
            .SelectMany(deck => deck.Cards)
            .Where(card => !importedCardIds.Contains(card.Id) && !retainedCardIds.Contains(card.Id))
            .Select(card => card.Id)
            .Distinct()
            .ToArray();

        var cardsRemainingAfterImport = collection.Decks
            .Where(deck => !replacedDeckIds.Contains(deck.Id))
            .SelectMany(deck => deck.Cards)
            .Select(card => card.NoteId)
            .Concat(result.Cards.Select(card => card.NoteId))
            .ToHashSet();
        Guid[] notesToDelete = collection.Decks
            .Where(deck => replacedDeckIds.Contains(deck.Id))
            .SelectMany(deck => deck.Cards)
            .Where(card => cardsToDelete.Contains(card.Id))
            .Select(card => card.NoteId)
            .Where(noteId => !cardsRemainingAfterImport.Contains(noteId))
            .Distinct()
            .ToArray();

        return new ImportDeletionPlan(cardsToDelete, notesToDelete);
    }

    public void Commit(Collection collection, ImportResult result) =>
        Commit(collection, result, PlanDeletions(collection, result));

    public void Commit(Collection collection, ImportResult result, ImportDeletionPlan deletionPlan)
    {
        string summary = $"{result.foundCardCount} cards and {result.foundNoteCount} notes found, " +
                         $"{result.addedCardCount} new cards, {result.addedNoteCount} new notes, " +
                         $"{result.SkippedCardCount} skipped cards, {result.SkippedNoteCount} skipped notes, " +
                         $"{result.Decks.Count} decks; deleting {deletionPlan.CardCount} cards and {deletionPlan.NoteCount} notes";
        Logger.Info("Committing Anki import: {0}", summary);
        try
        {
            var addedCards = new List<Card>();
            var updatedCards = new List<Card>();
            _unitOfWork.Run(() =>
            {
                foreach (Guid cardId in deletionPlan.CardIds)
                    _cardStore.Delete(cardId);

                var notesToCommit = result.Notes.ToDictionary(note => note.Id);
                foreach (Guid noteId in result.NotesWithoutMappedField)
                {
                    if (notesToCommit.TryGetValue(noteId, out Note? importedNote) &&
                        _noteStore.Read(noteId) is { } existingNote)
                    {
                        notesToCommit[noteId] = new Note(
                            importedNote.Id,
                            importedNote.Frontside,
                            importedNote.Backside,
                            importedNote.Type,
                            existingNote.Notes);
                    }
                }

                foreach (Note note in notesToCommit.Values)
                    _noteStore.Upsert(note);

                foreach (Card importedCard in result.Cards)
                {
                    if (notesToCommit.TryGetValue(importedCard.NoteId, out Note? note))
                        note.ApplyTo(importedCard);
                    Card? existingCard = _cardStore.Read(importedCard.Id);
                    if (existingCard is not null)
                    {
                        // Keep the account's own progress; if it never studied the card
                        // (e.g. another account imported it), the imported progress wins.
                        if (_cardStore.HasProgress(importedCard.Id))
                            importedCard.PreserveProgressFrom(existingCard);
                        updatedCards.Add(importedCard);
                    }
                    else
                    {
                        addedCards.Add(importedCard);
                    }

                    _cardStore.Upsert(importedCard);
                }

                foreach (Guid noteId in deletionPlan.NoteIds)
                    _noteStore.Delete(noteId);

                foreach (Deck importedDeck in result.Decks)
                {
                    importedDeck.SetCollection(collection.Id);
                    Deck? existingDeck = collection.Decks.FirstOrDefault(deck => deck.Id == importedDeck.Id);
                    Deck targetDeck;
                    if (existingDeck is null)
                    {
                        collection.AddDeck(importedDeck);
                        targetDeck = importedDeck;
                    }
                    else
                    {
                        existingDeck.SetName(importedDeck.Name);
                        existingDeck.SetNotes(importedDeck.Notes);
                        targetDeck = existingDeck;
                    }
                    _deckStore.Upsert(targetDeck);
                }

                _idMapper.Commit();
            });

            _eventQueue.Publish(new CollectionImported(
                deletionPlan.CardIds.ToArray(),
                deletionPlan.NoteIds.ToArray(),
                addedCards,
                updatedCards,
                result.Decks.ToArray()));
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Anki import commit failed: {0}", summary);
            throw;
        }
    }

}
