namespace Ankilingo.Models.Events.Messages;

/// <summary>Published each time a pair is matched correctly in a matching session.</summary>
public sealed record MatchingPairMatched : EventMessage;
