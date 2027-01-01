using System;
using System.Collections.Generic;

namespace Ankilingo.Models.events;

/// <summary>Published after a note and all of its cards have been deleted.</summary>
public sealed record NoteDeleted(
    Guid NoteId,
    IReadOnlyList<Guid> CardIds) : EventMessage;
