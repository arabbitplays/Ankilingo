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

public sealed class AnkiImportMapper
{
    private readonly ProgressService _progressService;
    private readonly AnkiIdMapper _idMapper;

    public AnkiImportMapper(ProgressService progressService, AnkiIdMapper idMapper)
    {
        _progressService = progressService;
        _idMapper = idMapper;
    }

    public ImportResult Map(AnkiImportData source) => Map(source, Collection.DefaultId);

    /// <param name="existingDecks">
    ///     Decks already in the collection. An imported deck whose name matches one of them, ignoring
    ///     case, is mapped onto it instead of becoming a second deck with the same name.
    /// </param>
    public ImportResult Map(
        AnkiImportData source,
        Guid collectionId,
        IReadOnlyCollection<Deck>? existingDecks = null)
    {
        if (collectionId == Guid.Empty)
            throw new ArgumentException("Collection id cannot be empty.", nameof(collectionId));

        _idMapper.UseCollection(collectionId);
        Dictionary<string, AnkiModel> modelsById = source.Models.ToDictionary(model => model.Id);
        Dictionary<string, Note> notesByAnkiId = MapNotes(
            source.Notes, modelsById, out int addedNoteCount, out HashSet<Guid> notesWithoutMappedField);
        Dictionary<string, Deck> decksByAnkiId = MapDecks(source.Decks, collectionId, existingDecks ?? []);

        Dictionary<string, Deck> siblingDecksByNoteId = ResolveSiblingDecks(source, notesByAnkiId, decksByAnkiId);
        CardMapping cardMapping = MapCards(source, notesByAnkiId, decksByAnkiId, siblingDecksByNoteId);
        AddMissingReverseCards(notesByAnkiId, decksByAnkiId, siblingDecksByNoteId, cardMapping);
        RemoveEmptyDecks(decksByAnkiId);

        return CreateImportResult(source, notesByAnkiId, decksByAnkiId, cardMapping,
            addedNoteCount) with { NotesWithoutMappedField = notesWithoutMappedField };
    }

    private Dictionary<string, Note> MapNotes(
        IReadOnlyList<AnkiSourceNote> sourceNotes,
        IReadOnlyDictionary<string, AnkiModel> modelsById,
        out int addedNoteCount,
        out HashSet<Guid> notesWithoutMappedField)
    {
        var notesByAnkiId = new Dictionary<string, Note>();
        notesWithoutMappedField = new HashSet<Guid>();
        addedNoteCount = 0;

        foreach (AnkiSourceNote sourceNote in sourceNotes)
        {
            if (!modelsById.TryGetValue(sourceNote.ModelId, out AnkiModel? model) ||
                !TryMapNoteSides(model, sourceNote.Fields, out string front, out string back))
            {
                continue;
            }

            string notes = MapNotesField(model, sourceNote.Fields);
            Guid noteId = GetOrCreateId(sourceNote.Id, out bool isNew);
            if (isNew)
                addedNoteCount++;

            notesByAnkiId[sourceNote.Id] = new Note(
                noteId,
                front,
                back,
                model.Type,
                notes);
            if (model.NotesField is null)
                notesWithoutMappedField.Add(noteId);
        }

        return notesByAnkiId;
    }

    private static bool TryMapNoteSides(AnkiModel model, string[] sourceFields, out string front, out string back)
    {
        if (model.Name.Equals("Lückentext", StringComparison.OrdinalIgnoreCase))
        {
            (front, back) = MapClozeField(sourceFields);
            return sourceFields.Length > 0;
        }

        if (!TryGetMappedFieldIndices(model, sourceFields.Length, out int frontIndex, out int backIndex))
        {
            front = string.Empty;
            back = string.Empty;
            return false;
        }

        front = FormatField(sourceFields[frontIndex]);
        back = FormatField(sourceFields[backIndex]);
        return true;
    }

    private static string MapNotesField(AnkiModel model, string[] sourceFields)
    {
        if (model.NotesField is null)
            return string.Empty;

        int index = Array.IndexOf(model.Fields.ToArray(), model.NotesField);
        return index >= 0 && index < sourceFields.Length
            ? FormatField(sourceFields[index])
            : string.Empty;
    }

    private static (string Front, string Back) MapClozeField(string[] sourceFields)
    {
        if (sourceFields.Length == 0)
            return (string.Empty, string.Empty);

        string[] lines = sourceFields[0].Split("<br>", StringSplitOptions.None);
        string back = string.Join("\n", lines.Skip(1).Select(ClozeParser.StripCloze));
        return (lines[0], back);
    }

    private static bool TryGetMappedFieldIndices(
        AnkiModel model,
        int sourceFieldCount,
        out int frontIndex,
        out int backIndex)
    {
        frontIndex = -1;
        backIndex = -1;
        if (model.FrontField is null || model.BackField is null)
            return false;

        frontIndex = Array.IndexOf(model.Fields.ToArray(), model.FrontField);
        backIndex = Array.IndexOf(model.Fields.ToArray(), model.BackField);
        return frontIndex >= 0 && backIndex >= 0 &&
               frontIndex < sourceFieldCount && backIndex < sourceFieldCount;
    }

    private Dictionary<string, Deck> MapDecks(
        IReadOnlyList<AnkiSourceDeck> sourceDecks,
        Guid collectionId,
        IReadOnlyCollection<Deck> existingDecks)
    {
        var existingByName = new Dictionary<string, Deck>(StringComparer.OrdinalIgnoreCase);
        foreach (Deck existing in existingDecks)
            existingByName.TryAdd(existing.Name, existing);

        // Deck names are unique per collection, so a deck of the same name is the deck to import
        // into, whichever id it has. Those matches are claimed first, so that a deck mapped by
        // Anki id cannot take over, and rename, a deck another imported deck matched by name.
        var decksByAnkiId = new Dictionary<string, Deck>();
        var claimedIds = new HashSet<Guid>();
        foreach (AnkiSourceDeck sourceDeck in sourceDecks)
        {
            if (!existingByName.TryGetValue(sourceDeck.Name, out Deck? sameName))
                continue;

            if (_idMapper.GetGuid(sourceDeck.Id) is null)
                _idMapper.Add(sourceDeck.Id, sameName.Id);
            decksByAnkiId[sourceDeck.Id] = new Deck(sameName.Id, sameName.Name, collectionId);
            claimedIds.Add(sameName.Id);
        }

        foreach (AnkiSourceDeck sourceDeck in sourceDecks)
        {
            if (decksByAnkiId.ContainsKey(sourceDeck.Id))
                continue;

            Guid deckId = GetOrCreateId(sourceDeck.Id, out _);
            if (!claimedIds.Add(deckId))
                deckId = Guid.NewGuid();
            decksByAnkiId[sourceDeck.Id] = new Deck(deckId, sourceDeck.Name, collectionId);
        }
        return decksByAnkiId;
    }

    /// <summary>
    /// Picks one deck per note so that all sibling cards end up together. The deck that
    /// holds the majority of the note's cards wins; ties prefer the deck of the lowest
    /// template index, then the lowest card id.
    /// </summary>
    private static Dictionary<string, Deck> ResolveSiblingDecks(
        AnkiImportData source,
        IReadOnlyDictionary<string, Note> notesByAnkiId,
        IReadOnlyDictionary<string, Deck> decksByAnkiId)
    {
        var votesByNote = new Dictionary<string, Dictionary<string, DeckVote>>();
        foreach (AnkiSourceCard sourceCard in source.Cards)
        {
            if (!notesByAnkiId.TryGetValue(sourceCard.NoteId, out Note? note) ||
                !note.SupportsTemplate(sourceCard.Ord) ||
                !decksByAnkiId.TryGetValue(sourceCard.DeckId, out Deck? deck))
            {
                continue;
            }

            if (!votesByNote.TryGetValue(sourceCard.NoteId, out Dictionary<string, DeckVote>? votes))
                votesByNote[sourceCard.NoteId] = votes = new Dictionary<string, DeckVote>();

            if (!votes.TryGetValue(sourceCard.DeckId, out DeckVote? vote))
                votes[sourceCard.DeckId] = vote = new DeckVote(deck);

            vote.Add(sourceCard);
        }

        return votesByNote.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Values
                .OrderByDescending(vote => vote.Count)
                .ThenBy(vote => vote.MinOrd)
                .ThenBy(vote => vote.MinCardId, StringComparer.Ordinal)
                .ThenBy(vote => vote.Deck.Id)
                .First()
                .Deck);
    }

    private sealed class DeckVote(Deck deck)
    {
        public Deck Deck { get; } = deck;
        public int Count { get; private set; }
        public int MinOrd { get; private set; } = int.MaxValue;
        public string MinCardId { get; private set; } = string.Empty;

        public void Add(AnkiSourceCard card)
        {
            Count++;
            MinOrd = Math.Min(MinOrd, card.Ord);
            if (MinCardId.Length == 0 || string.CompareOrdinal(card.Id, MinCardId) < 0)
                MinCardId = card.Id;
        }
    }

    private CardMapping MapCards(
        AnkiImportData source,
        IReadOnlyDictionary<string, Note> notesByAnkiId,
        IReadOnlyDictionary<string, Deck> decksByAnkiId,
        IReadOnlyDictionary<string, Deck> siblingDecksByNoteId)
    {
        var result = new CardMapping();
        foreach (AnkiSourceCard sourceCard in source.Cards)
        {
            if (!TryMapSourceCard(sourceCard, source.CollectionCreatedAt,
                    notesByAnkiId, decksByAnkiId, siblingDecksByNoteId,
                    out Card? card, out bool isNew))
            {
                result.SkippedCount++;
                continue;
            }

            if (isNew)
                result.AddedCount++;

            result.CardsByAnkiId[sourceCard.Id] = card!;
            if (card!.TemplateIdx == CardTemplate.Forward)
                result.ForwardCardsByNoteId[sourceCard.NoteId] = (sourceCard, card);
        }
        return result;
    }

    private bool TryMapSourceCard(
        AnkiSourceCard sourceCard,
        DateTimeOffset collectionCreatedAt,
        IReadOnlyDictionary<string, Note> notesByAnkiId,
        IReadOnlyDictionary<string, Deck> decksByAnkiId,
        IReadOnlyDictionary<string, Deck> siblingDecksByNoteId,
        out Card? card,
        out bool isNew)
    {
        card = null;
        isNew = false;
        if (!notesByAnkiId.TryGetValue(sourceCard.NoteId, out Note? note) ||
            !note.SupportsTemplate(sourceCard.Ord))
        {
            return false;
        }

        if (!siblingDecksByNoteId.TryGetValue(sourceCard.NoteId, out Deck? deck) &&
            !decksByAnkiId.TryGetValue(sourceCard.DeckId, out deck))
        {
            return false;
        }

        Progress progress = ReadProgress(sourceCard.Type, sourceCard.Interval);
        DateTimeOffset dueUtc = GetDueUtc(sourceCard, collectionCreatedAt, progress);
        Guid cardId = GetOrCreateId(sourceCard.Id, out isNew);
        // Anki's card ordinal is the template index: ord 0 of the basic note types is the
        // forward card (CardTemplate.Forward), ord 1 of the reversed ones the reverse card.
        card = note.GenerateCard(cardId, progress, dueUtc, sourceCard.Ord, sourceCard.Lapses);
        note.AddCard(card);
        deck.AddNote(note);
        return true;
    }

    private void AddMissingReverseCards(
        IReadOnlyDictionary<string, Note> notesByAnkiId,
        IReadOnlyDictionary<string, Deck> decksByAnkiId,
        IReadOnlyDictionary<string, Deck> siblingDecksByNoteId,
        CardMapping mapping)
    {
        foreach (var (ankiNoteId, forward) in mapping.ForwardCardsByNoteId)
        {
            Note note = notesByAnkiId[ankiNoteId];
            if (!note.SupportsTemplate(CardTemplate.Reverse) || HasReverseCard(note, mapping.CardsByAnkiId.Values))
                continue;

            string generatedAnkiCardId = forward.Source.Id + $":template:{CardTemplate.Reverse}";
            Guid cardId = GetOrCreateId(generatedAnkiCardId, out bool isNew);
            if (isNew)
                mapping.AddedCount++;

            Card reverseCard = note.GenerateCard(
                cardId, forward.Card.Progress, forward.Card.DueUtc, CardTemplate.Reverse, forward.Card.Lapses);
            Deck reverseDeck = siblingDecksByNoteId.TryGetValue(ankiNoteId, out Deck? resolvedDeck)
                ? resolvedDeck
                : decksByAnkiId[forward.Source.DeckId];
            note.AddCard(reverseCard);
            reverseDeck.AddNote(note);
            mapping.CardsByAnkiId[generatedAnkiCardId] = reverseCard;
        }
    }

    private static bool HasReverseCard(Note note, IEnumerable<Card> cards) =>
        cards.Any(card => card.NoteId == note.Id && card.TemplateIdx == CardTemplate.Reverse);

    private static void RemoveEmptyDecks(Dictionary<string, Deck> decksByAnkiId)
    {
        foreach (string deckId in decksByAnkiId
                     .Where(pair => pair.Value.GetCardCount() == 0)
                     .Select(pair => pair.Key)
                     .ToList())
        {
            decksByAnkiId.Remove(deckId);
        }
    }

    private static ImportResult CreateImportResult(
        AnkiImportData source,
        Dictionary<string, Note> notesByAnkiId,
        Dictionary<string, Deck> decksByAnkiId,
        CardMapping cardMapping,
        int addedNoteCount) =>
        new(
            decksByAnkiId.Values.ToList(),
            notesByAnkiId.Values.ToList(),
            cardMapping.CardsByAnkiId.Values.ToList(),
            source.Notes.Count,
            source.Cards.Count,
            source.Notes.Count - notesByAnkiId.Count,
            cardMapping.SkippedCount,
            addedNoteCount,
            cardMapping.AddedCount);

    private Guid GetOrCreateId(string ankiId, out bool isNew)
    {
        Guid? id = _idMapper.GetGuid(ankiId);
        if (id is not null)
        {
            isNew = false;
            return id.Value;
        }

        Guid newId = Guid.NewGuid();
        _idMapper.Add(ankiId, newId);
        isNew = true;
        return newId;
    }

    private Progress ReadProgress(int type, int interval)
    {
        if (type == 0)
            return Progress.Create();
        if (interval == 0)
            return new Progress(ProgressState.NEW, 0);
        int level = _progressService.CalculateProgressLevelFromInterval(ProgressState.BACKLOG, TimeSpan.FromDays(interval));
        return new Progress(ProgressState.BACKLOG, level);
    }

    private DateTimeOffset GetDueUtc(AnkiSourceCard sourceCard, DateTimeOffset collectionCreatedAt, Progress progress) =>
        progress.State == ProgressState.UNTOUCHED
            ? _progressService.GetDueUtc(progress)
            : sourceCard.Queue == 2
                ? GetImportedReviewDueUtc(sourceCard.Due, collectionCreatedAt, progress)
                : _progressService.GetDueUtc(progress);

    private static string FormatField(string value) =>
        ClozeParser.StripCloze(value.Replace("<br>", "\n", StringComparison.Ordinal));

    private DateTimeOffset GetImportedReviewDueUtc(long ankiDue, DateTimeOffset collectionCreatedAt, Progress progress)
    {
        try
        {
            DateOnly collectionCreatedDate = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTime(collectionCreatedAt, TimeZoneInfo.Local).DateTime);
            DateOnly dueDate = collectionCreatedDate.AddDays(checked((int)ankiDue));
            return LocalDay.GetStartUtc(dueDate, TimeZoneInfo.Local);
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or OverflowException)
        {
            NLog.LogManager.GetCurrentClassLogger().Warn(ex,
                "Anki review due day {0} is outside the supported range; using an interval-based due time.", ankiDue);
            return _progressService.GetDueUtc(progress);
        }
    }

    private sealed class CardMapping
    {
        public Dictionary<string, Card> CardsByAnkiId { get; } = new();
        public Dictionary<string, (AnkiSourceCard Source, Card Card)> ForwardCardsByNoteId { get; } = new();
        public int SkippedCount { get; set; }
        public int AddedCount { get; set; }
    }
}
