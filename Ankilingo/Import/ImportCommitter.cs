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
    private readonly IDeckStore _deckStore;
    private readonly INoteStore _noteStore;
    private readonly ICardStore _cardStore;
    private readonly EventMessageQueue _eventQueue;
    private readonly IUnitOfWork _unitOfWork;

    public ImportCommitter(
        IDeckStore deckStore,
        INoteStore noteStore,
        ICardStore cardStore,
        EventMessageQueue eventQueue,
        IUnitOfWork unitOfWork)
    {
        _deckStore = deckStore ?? throw new ArgumentNullException(nameof(deckStore));
        _noteStore = noteStore ?? throw new ArgumentNullException(nameof(noteStore));
        _cardStore = cardStore ?? throw new ArgumentNullException(nameof(cardStore));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public ImportDeletionPlan PlanDeletions(Collection collection, ImportResult result) =>
        result.DeckMode == DeckImportMode.Merge
            ? PlanMergeDeletions(result)
            : PlanReplaceDeletions(collection, result);

    /// <summary>
    ///     Merging keeps every note that is not part of the import, so only cards an imported note
    ///     no longer generates (e.g. the reverse card after switching to one direction) are deleted.
    /// </summary>
    private ImportDeletionPlan PlanMergeDeletions(ImportResult result)
    {
        var importedCardIds = result.Cards.Select(card => card.Id).ToHashSet();
        Guid[] cardsToDelete = result.Notes
            .SelectMany(note => _cardStore.ReadAllFromNote(note.Id))
            .Where(card => !importedCardIds.Contains(card.Id))
            .Select(card => card.Id)
            .Distinct()
            .ToArray();
        return new ImportDeletionPlan(cardsToDelete, []);
    }

    private static ImportDeletionPlan PlanReplaceDeletions(Collection collection, ImportResult result)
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

        // A note of a replaced deck goes when the import drops it, even when it has no cards
        // left that would lead to it; deleting it takes its remaining cards along.
        var notesRemainingAfterImport = collection.Decks
            .Where(deck => !replacedDeckIds.Contains(deck.Id))
            .SelectMany(deck => deck.NoteIds)
            .Concat(result.Notes.Select(note => note.Id))
            .Concat(result.Cards.Select(card => card.NoteId))
            .ToHashSet();
        Guid[] notesToDelete = collection.Decks
            .Where(deck => replacedDeckIds.Contains(deck.Id))
            .SelectMany(deck => deck.NoteIds)
            .Where(noteId => !notesRemainingAfterImport.Contains(noteId))
            .Distinct()
            .ToArray();

        return new ImportDeletionPlan(cardsToDelete, notesToDelete);
    }

    public void Commit(Collection collection, ImportResult result, IImportIdMap? idMap = null) =>
        Commit(collection, result, PlanDeletions(collection, result), idMap);

    /// <param name="idMap">
    ///     Ids the importer created while mapping; they are committed in the same unit of work as
    ///     the import, before <see cref="CollectionImported" /> is published.
    /// </param>
    public void Commit(
        Collection collection,
        ImportResult result,
        ImportDeletionPlan deletionPlan,
        IImportIdMap? idMap = null)
    {
        string summary = $"{result.foundCardCount} cards and {result.foundNoteCount} notes found, " +
                         $"{result.addedCardCount} new cards, {result.addedNoteCount} new notes, " +
                         $"{result.SkippedCardCount} skipped cards, {result.SkippedNoteCount} skipped notes, " +
                         $"{result.Decks.Count} decks ({result.DeckMode}); deleting {deletionPlan.CardCount} cards and {deletionPlan.NoteCount} notes";
        Logger.Info("Committing import: {0}", summary);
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

                // Decks first: a note is stored in its deck, so the deck row must exist.
                var deckIdByNoteId = new Dictionary<Guid, Guid>();
                foreach (Deck importedDeck in result.Decks)
                {
                    importedDeck.SetCollection(collection.Id);
                    DetachFromOtherDecks(collection, importedDeck);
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
                        existingDeck.SetNotes(result.DeckMode == DeckImportMode.Merge
                            ? MergeNotes(existingDeck.Notes, importedDeck.Notes)
                            : importedDeck.Notes);
                        targetDeck = existingDeck;
                    }
                    _deckStore.Upsert(targetDeck);
                    foreach (Guid noteId in targetDeck.NoteIds)
                        deckIdByNoteId[noteId] = targetDeck.Id;
                }

                // A note the import puts in no deck keeps the deck it has; a new one has no
                // card either (every mapped card puts its note in a deck), so it is not stored.
                foreach (Note note in notesToCommit.Values)
                {
                    if (deckIdByNoteId.TryGetValue(note.Id, out Guid deckId))
                        _noteStore.Upsert(note, deckId);
                    else
                        _noteStore.Update(note);
                }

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

                idMap?.Commit();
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
            Logger.Error(ex, "Import commit failed: {0}", summary);
            throw;
        }
    }

    /// <summary>
    ///     A note belongs to exactly one deck. The deck store moves the note on upsert; this
    ///     keeps the in-memory collection in step with it.
    /// </summary>
    private static void DetachFromOtherDecks(Collection collection, Deck importedDeck)
    {
        foreach (Deck deck in collection.Decks.Where(deck => deck.Id != importedDeck.Id))
            foreach (Note note in importedDeck.Notes)
                deck.RemoveNote(note.Id);
    }

    /// <summary>Existing notes keep their position (with imported content); new notes are appended.</summary>
    private static IEnumerable<Note> MergeNotes(IReadOnlyList<Note> existingNotes, IReadOnlyList<Note> importedNotes)
    {
        var importedById = importedNotes.ToDictionary(note => note.Id);
        var existingIds = existingNotes.Select(note => note.Id).ToHashSet();
        return existingNotes
            .Select(note => importedById.GetValueOrDefault(note.Id, note))
            .Concat(importedNotes.Where(note => !existingIds.Contains(note.Id)));
    }
}
