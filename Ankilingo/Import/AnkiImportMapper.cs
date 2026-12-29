using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;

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

    public ImportResult Map(AnkiImportData source)
    {
        Dictionary<string, AnkiModel> modelsById = source.Models.ToDictionary(model => model.Id);
        Dictionary<string, Note> notesByAnkiId = MapNotes(
            source.Notes, modelsById, out int addedNoteCount, out HashSet<Guid> notesWithoutMappedField);
        Dictionary<string, Deck> decksByAnkiId = MapDecks(source.Decks);

        CardMapping cardMapping = MapCards(source, notesByAnkiId, decksByAnkiId);
        AddMissingReverseCards(notesByAnkiId, decksByAnkiId, cardMapping);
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

    private Dictionary<string, Deck> MapDecks(IReadOnlyList<AnkiSourceDeck> sourceDecks)
    {
        var decksByAnkiId = new Dictionary<string, Deck>();
        foreach (AnkiSourceDeck sourceDeck in sourceDecks)
        {
            Guid deckId = GetOrCreateId(sourceDeck.Id, out _);
            decksByAnkiId[sourceDeck.Id] = new Deck(deckId, sourceDeck.Name);
        }
        return decksByAnkiId;
    }

    private CardMapping MapCards(
        AnkiImportData source,
        IReadOnlyDictionary<string, Note> notesByAnkiId,
        IReadOnlyDictionary<string, Deck> decksByAnkiId)
    {
        var result = new CardMapping();
        foreach (AnkiSourceCard sourceCard in source.Cards)
        {
            if (!TryMapSourceCard(sourceCard, source.CollectionCreatedAt,
                    notesByAnkiId, decksByAnkiId, out Card? card, out bool isNew))
            {
                result.SkippedCount++;
                continue;
            }

            if (isNew)
                result.AddedCount++;

            result.CardsByAnkiId[sourceCard.Id] = card!;
            if (card!.TemplateIdx == 0)
                result.ForwardCardsByNoteId[sourceCard.NoteId] = (sourceCard, card);
        }
        return result;
    }

    private bool TryMapSourceCard(
        AnkiSourceCard sourceCard,
        DateTimeOffset collectionCreatedAt,
        IReadOnlyDictionary<string, Note> notesByAnkiId,
        IReadOnlyDictionary<string, Deck> decksByAnkiId,
        out Card? card,
        out bool isNew)
    {
        card = null;
        isNew = false;
        if (!notesByAnkiId.TryGetValue(sourceCard.NoteId, out Note? note) ||
            !decksByAnkiId.TryGetValue(sourceCard.DeckId, out Deck? deck) ||
            !IsSupportedTemplate(sourceCard.Ord, note.Type))
        {
            return false;
        }

        Progress progress = ReadProgress(sourceCard.Type, sourceCard.Interval);
        DateTimeOffset dueUtc = GetDueUtc(sourceCard, collectionCreatedAt, progress);
        Guid cardId = GetOrCreateId(sourceCard.Id, out isNew);
        card = CreateCard(cardId, note, progress, dueUtc, sourceCard.Ord, sourceCard.Lapses);
        deck.AddCard(card);
        return true;
    }

    private static bool IsSupportedTemplate(int templateIdx, NoteType noteType) =>
        templateIdx is >= 0 and <= 1 &&
        (templateIdx == 0 || noteType == NoteType.BothDirections);

    private static Card CreateCard(
        Guid cardId,
        Note note,
        Progress progress,
        DateTimeOffset dueUtc,
        int templateIdx,
        int lapses)
    {
        bool reversed = templateIdx == 1;
        return new Card(cardId, note.Id, progress, dueUtc,
            reversed ? note.Backside : note.Frontside,
            reversed ? note.Frontside : note.Backside,
            templateIdx,
            lapses,
            note.Notes);
    }

    private void AddMissingReverseCards(
        IReadOnlyDictionary<string, Note> notesByAnkiId,
        IReadOnlyDictionary<string, Deck> decksByAnkiId,
        CardMapping mapping)
    {
        foreach (var (ankiNoteId, forward) in mapping.ForwardCardsByNoteId)
        {
            Note note = notesByAnkiId[ankiNoteId];
            if (note.Type != NoteType.BothDirections || HasReverseCard(note, mapping.CardsByAnkiId.Values))
                continue;

            string generatedAnkiCardId = forward.Source.Id + ":template:1";
            Guid cardId = GetOrCreateId(generatedAnkiCardId, out bool isNew);
            if (isNew)
                mapping.AddedCount++;

            var reverseCard = new Card(cardId, note.Id, forward.Card.Progress, forward.Card.DueUtc,
                note.Backside, note.Frontside, 1, forward.Card.Lapses, note.Notes);
            decksByAnkiId[forward.Source.DeckId].AddCard(reverseCard);
            mapping.CardsByAnkiId[generatedAnkiCardId] = reverseCard;
        }
    }

    private static bool HasReverseCard(Note note, IEnumerable<Card> cards) =>
        cards.Any(card => card.NoteId == note.Id && card.TemplateIdx == 1);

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
