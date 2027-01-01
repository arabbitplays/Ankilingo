using System;
using System.Collections.Generic;

namespace Ankilingo.Models.collection;

/// <summary>Card and note ids removed as a consequence of deleting a deck.</summary>
public sealed record DeckDeletionResult(
    IReadOnlyList<Guid> RemovedCardIds,
    IReadOnlyList<Guid> RemovedNoteIds)
{
    public static DeckDeletionResult Empty { get; } =
        new(Array.Empty<Guid>(), Array.Empty<Guid>());

    public bool HasChanges => RemovedCardIds.Count > 0 || RemovedNoteIds.Count > 0;
}
