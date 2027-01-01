using Ankilingo.Models.Decks;

namespace Ankilingo.Models.Events.Messages;

/// <summary>Published after a new deck has been persisted.</summary>
public sealed record DeckCreated(Deck Deck) : EventMessage;
