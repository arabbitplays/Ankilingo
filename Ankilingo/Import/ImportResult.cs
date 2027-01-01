using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;

namespace Ankilingo.Import;

public sealed record ImportResult(
    IReadOnlyList<Deck> Decks,
    IReadOnlyList<Note> Notes,
    IReadOnlyList<Card> Cards,
    int foundNoteCount,
    int foundCardCount,
    int SkippedNoteCount,
    int SkippedCardCount,
    int addedNoteCount,
    int addedCardCount)
{
    /// <summary>Note IDs whose Notes value had no mapped Anki field.</summary>
    public IReadOnlySet<Guid> NotesWithoutMappedField { get; init; } = new HashSet<Guid>();

    /// <summary>How <see cref="Decks" /> combine with existing decks of the same id.</summary>
    public DeckImportMode DeckMode { get; init; } = DeckImportMode.Replace;

    public ImportResult(Dictionary<string, Deck> deckMap, Dictionary<string, Note> noteMap,
        Dictionary<string, Card> cardMap, int foundNoteCount, int foundCardCount,
        int skippedNoteCount, int skippedCardCount, int addedNoteCount, int addedCardCount)
        : this(deckMap.Values.ToList(), noteMap.Values.ToList(), cardMap.Values.ToList(),
            foundNoteCount, foundCardCount, skippedNoteCount, skippedCardCount, addedNoteCount, addedCardCount)
    {
    }
}
