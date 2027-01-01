using System;
using System.Collections.Generic;

namespace Ankilingo.Models.events;

/// <summary>Published after a deck (and any subdecks) has been renamed.</summary>
public sealed record DeckRenamed(
    IReadOnlyList<Guid> DeckIds,
    string OldPath,
    string NewPath) : EventMessage;
