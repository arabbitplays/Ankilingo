using System;
using System.Collections.Generic;
using Ankilingo.Models.Cards;

namespace Ankilingo.Models.Notes;

/// <summary>Describes the note state and card changes produced by saving a note.</summary>
public sealed record NoteUpdateResult(
    Note Note,
    IReadOnlyList<Card> CreatedCards,
    IReadOnlyList<Guid> RemovedCardIds)
{
    /// <summary>Existing cards whose content was updated from the note.</summary>
    public IReadOnlyList<Card> UpdatedCards { get; init; } = Array.Empty<Card>();

    public bool HasCardChanges => CreatedCards.Count > 0 || RemovedCardIds.Count > 0;
}
