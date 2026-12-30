using System;
using Ankilingo.Models.events;
using NLog;

namespace Ankilingo.Services.events;

/// <summary>Logs event messages published through the <see cref="EventMessageQueue" />.</summary>
public sealed class EventLogger
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public void Subscribe(EventMessageQueue eventQueue)
    {
        ArgumentNullException.ThrowIfNull(eventQueue);
        eventQueue.Subscribe(LogEvent);
    }

    private static void LogEvent(EventMessage message)
    {
        switch (message)
        {
            case StandardCardCompleted:
            case MatchingPairMatched:
            case HardModeCardCompleted:
                break;
            case StandardSessionFinished standardSession:
                Logger.Info(
                    "Learning session finished: {0} cards learned, {1} lapses.",
                    standardSession.LearnedCards,
                    standardSession.Lapses);
                break;
            case MatchingSessionFinished matchingSession:
                Logger.Info(
                    "Matching session finished: {0} cards matched, {1} mistakes, longest correct streak {2}.",
                    matchingSession.MatchedCards,
                    matchingSession.Mistakes,
                    matchingSession.LongestStreak);
                break;
            case HardModeSessionFinished hardModeSession:
                Logger.Info(
                    "Hard mode session finished: {0} cards completed, {1} false answers.",
                    hardModeSession.CompletedCards,
                    hardModeSession.FalseAnswers);
                break;
            default:
                Logger.Info("Event message: {0}", message);
                break;
        }
    }
}
