using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;
using Ankilingo.Models.notes;

namespace Ankilingo.Models.events;

/// <summary>Published after a new note and all of its generated cards have been persisted.</summary>
public sealed record NoteCreated(
    Note Note,
    IReadOnlyList<Card> Cards,
    Guid? DeckId = null) : EventMessage;
