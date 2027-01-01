using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Import;

/// <summary>
///     Maps CSV rows to an <see cref="ImportResult" /> that merges into the collection.
///     A row whose ID names a note of the target collection updates that note and keeps its cards
///     (and so their progress); any other row creates a note. A row whose ID names a note of another
///     collection creates a copy with a new ID, so importing never takes notes out of another
///     collection.
/// </summary>
public sealed class CsvImportMapper
{
    /// <summary>Deck for new notes whose row has no deck name.</summary>
    public const string FallbackDeckName = "Imported";

    private readonly ProgressService _progressService;
    private readonly INoteStore _noteStore;
    private readonly ICardStore _cardStore;

    public CsvImportMapper(ProgressService progressService, INoteStore noteStore, ICardStore cardStore)
    {
        _progressService = progressService ?? throw new ArgumentNullException(nameof(progressService));
        _noteStore = noteStore ?? throw new ArgumentNullException(nameof(noteStore));
        _cardStore = cardStore ?? throw new ArgumentNullException(nameof(cardStore));
    }

    public ImportResult Map(CsvImportData source, Collection collection)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(collection);

        var decksByName = new Dictionary<string, Deck>(StringComparer.OrdinalIgnoreCase);
        var notes = new List<Note>();
        var cards = new List<Card>();
        var seenIds = new HashSet<Guid>();
        var collectionNoteIds = collection.Decks.SelectMany(deck => deck.NoteIds).ToHashSet();
        int skippedNoteCount = 0;
        int addedNoteCount = 0;
        int addedCardCount = 0;

        foreach (CsvNoteRow row in source.Rows)
        {
            if (row.Id is { } id && !seenIds.Add(id))
                throw new ImportException($"Line {row.LineNumber}: note ID {id} appears more than once.");

            if (string.IsNullOrWhiteSpace(row.Front) && string.IsNullOrWhiteSpace(row.Back))
            {
                skippedNoteCount++;
                continue;
            }

            Note? existing = row.Id is { } existingId && collectionNoteIds.Contains(existingId)
                ? _noteStore.Read(existingId)
                : null;
            var note = new Note(
                existing?.Id ?? NewNoteId(row.Id),
                row.Front,
                row.Back,
                row.Type ?? existing?.Type ?? NoteType.Simple,
                row.Notes ?? existing?.Notes ?? string.Empty);
            if (existing is null)
                addedNoteCount++;

            addedCardCount += AddCards(note, existing is null ? [] : _cardStore.ReadAllFromNote(note.Id));
            cards.AddRange(note.Cards);
            notes.Add(note);
            ResolveDeck(row, existing, collection, decksByName).AddNote(note);
        }

        return new ImportResult(
            decksByName.Values.ToList(),
            notes,
            cards,
            source.Rows.Count,
            cards.Count,
            skippedNoteCount,
            0,
            addedNoteCount,
            addedCardCount) { DeckMode = DeckImportMode.Merge };
    }

    /// <summary>The row's ID for a new note, unless a note of another collection already uses it.</summary>
    private Guid NewNoteId(Guid? rowId) =>
        rowId is { } id && _noteStore.Read(id) is null ? id : Guid.NewGuid();

    /// <summary>Generates the note's cards, reusing stored cards per template. Returns the number of new cards.</summary>
    private int AddCards(Note note, IReadOnlyList<Card> storedCards)
    {
        var storedByTemplate = storedCards
            .GroupBy(card => card.TemplateIdx)
            .ToDictionary(group => group.Key, group => group.First());
        int added = 0;
        foreach (int templateIdx in note.SupportedTemplates)
        {
            Card card;
            if (storedByTemplate.TryGetValue(templateIdx, out Card? stored))
            {
                card = note.GenerateCard(stored.Id, stored.Progress, stored.DueUtc, templateIdx, stored.Lapses);
            }
            else
            {
                Progress progress = Progress.Create();
                card = note.GenerateCard(Guid.NewGuid(), progress, _progressService.GetDueUtc(progress), templateIdx);
                added++;
            }

            note.AddCard(card);
        }

        return added;
    }

    /// <summary>
    ///     The row's deck by name, reusing an existing deck of the collection with that name.
    ///     Without a name, a stored note stays in its current deck and a new note goes to
    ///     <see cref="FallbackDeckName" />.
    /// </summary>
    private static Deck ResolveDeck(
        CsvNoteRow row,
        Note? existing,
        Collection collection,
        Dictionary<string, Deck> decksByName)
    {
        string name = row.DeckName
                      ?? (existing is null
                          ? null
                          : collection.Decks.FirstOrDefault(deck => deck.HasNote(existing.Id))?.Name)
                      ?? FallbackDeckName;

        if (decksByName.TryGetValue(name, out Deck? deck))
            return deck;

        Deck? existingDeck = collection.Decks.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        deck = new Deck(existingDeck?.Id ?? Guid.NewGuid(), existingDeck?.Name ?? name, collection.Id);
        decksByName[name] = deck;
        return deck;
    }
}
