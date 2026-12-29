using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.notes;

namespace Ankilingo.Import;

public sealed class AnkiModel(string id, string name, IReadOnlyList<string> fields)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public IReadOnlyList<string> Fields { get; } = fields;
    public string? FrontField { get; set; } = fields.ElementAtOrDefault(0);
    public string? BackField { get; set; } = fields.ElementAtOrDefault(1) ?? fields.ElementAtOrDefault(0);
    public string? NotesField { get; set; }
    public NoteType Type { get; set; }
}

public sealed record AnkiSourceNote(string Id, string ModelId, string[] Fields);

public sealed record AnkiSourceCard(
    string Id, string NoteId, string DeckId, int Type, int Queue, long Due,
    int Interval, int Repetitions, int Lapses, int Ord);

public sealed record AnkiSourceDeck(string Id, string Name);

public sealed record AnkiImportData(
    IReadOnlyList<AnkiModel> Models,
    IReadOnlyList<AnkiSourceNote> Notes,
    IReadOnlyList<AnkiSourceCard> Cards,
    IReadOnlyList<AnkiSourceDeck> Decks,
    DateTimeOffset CollectionCreatedAt);
