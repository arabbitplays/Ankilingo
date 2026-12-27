using System.Collections.Generic;
using Ankilingo.Models;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.notes;
using Avalonia.Data;

namespace Ankilingo.Import;

public sealed record ImportResult(
    Dictionary<string, Deck> deckMap,
    Dictionary<string, Note> noteMap,
    Dictionary<string, Card> cardMap,
    int foundNoteCount,
    int foundCardCount,
    int SkippedNoteCount,
    int SkippedCardCount,
    int addedNoteCount,
    int addedCardCount);