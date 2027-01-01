using Ankilingo.Models.collection;

namespace Ankilingo.Models.events;

/// <summary>Published after a deck's metadata (such as its lock state) has been persisted.</summary>
public sealed record DeckUpdated(Deck Deck) : EventMessage;
