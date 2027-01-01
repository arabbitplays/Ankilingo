using Ankilingo.Models.Decks;

namespace Ankilingo.Models.Events.Messages;

/// <summary>Published after a deck's metadata (such as its lock state) has been persisted.</summary>
public sealed record DeckUpdated(Deck Deck) : EventMessage;
