namespace Ankilingo.Models.Events.Messages;

/// <summary>Published when a standard learning session has finished all its cards.</summary>
public sealed record StandardSessionFinished(int LearnedCards, int Lapses) : EventMessage;
