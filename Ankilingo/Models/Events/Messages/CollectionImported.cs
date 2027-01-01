using System;
using System.Collections.Generic;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Decks;

namespace Ankilingo.Models.Events.Messages;

/// <summary>Published after an Anki import commit has been fully persisted.</summary>
public sealed record CollectionImported(
    IReadOnlyList<Guid> RemovedCardIds,
    IReadOnlyList<Guid> RemovedNoteIds,
    IReadOnlyList<Card> AddedCards,
    IReadOnlyList<Card> UpdatedCards,
    IReadOnlyList<Deck> Decks) : EventMessage;
