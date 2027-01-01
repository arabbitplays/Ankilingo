using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;

namespace Ankilingo.Models.events;

/// <summary>Published after an Anki import commit has been fully persisted.</summary>
public sealed record CollectionImported(
    IReadOnlyList<Guid> RemovedCardIds,
    IReadOnlyList<Guid> RemovedNoteIds,
    IReadOnlyList<Card> AddedCards,
    IReadOnlyList<Card> UpdatedCards,
    IReadOnlyList<Deck> Decks) : EventMessage;
