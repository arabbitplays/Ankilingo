using System;
using Ankilingo.Models.Decks;

namespace Ankilingo.Models.Events.Messages;

/// <summary>
///     Published after a deck and all now-unreferenced cards/notes have been deleted.
///     <see cref="Result" /> lists the cards and notes removed as a consequence.
/// </summary>
public sealed record DeckDeleted(Guid DeckId, DeckDeletionResult Result) : EventMessage;
