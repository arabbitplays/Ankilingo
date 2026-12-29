using System;

namespace Ankilingo.Models.events;

/// <summary>Published when a hard mode session has completed all its cards.</summary>
public sealed record HardModeSessionFinished(int CompletedCards, int FalseAnswers) : EventMessage;
