namespace Ankilingo.Models.Events.Messages;

/// <summary>Published when a matching session finishes, either completed or timed out.</summary>
public sealed record MatchingSessionFinished(
    int MatchedCards,
    int Mistakes,
    int CurrentStreak = 0,
    int LongestStreak = 0) : EventMessage;
