using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Events.Messages;

/// <summary>Published after every card of a note has been moved to another deck.</summary>
public sealed record NoteMoved(
    Guid NoteId,
    IReadOnlyList<Guid> CardIds,
    IReadOnlyList<Guid> SourceDeckIds,
    Guid TargetDeckId) : EventMessage;
