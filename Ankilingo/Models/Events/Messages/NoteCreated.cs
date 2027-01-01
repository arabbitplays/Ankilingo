using System;
using System.Collections.Generic;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Notes;

namespace Ankilingo.Models.Events.Messages;

/// <summary>Published after a new note and all of its generated cards have been persisted.</summary>
public sealed record NoteCreated(
    Note Note,
    IReadOnlyList<Card> Cards,
    Guid? DeckId = null) : EventMessage;
