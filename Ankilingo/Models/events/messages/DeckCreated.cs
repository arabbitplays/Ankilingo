using Ankilingo.Models.collection;

namespace Ankilingo.Models.events;

/// <summary>Published after a new deck has been persisted.</summary>
public sealed record DeckCreated(Deck Deck) : EventMessage;
