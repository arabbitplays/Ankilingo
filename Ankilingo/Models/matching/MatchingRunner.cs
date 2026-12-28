using System;
using System.Collections.Generic;
using NLog;

namespace Ankilingo.Models.matching;

public enum MatchingResult
{
    Correct,
    Wrong,
    AlreadyMatched,
    Finished
}

/// <summary>
///     Advances a matching session from the frontend. Unlike <see cref="SessionRunner" />,
///     this runner never updates or persists card progress: matching is pure practice.
/// </summary>
public class MatchingRunner
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly MatchingSession _session;
    private bool _finishLogged;

    public MatchingRunner(MatchingSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public TimeSpan RemainingTime => _session.RemainingTime;
    public int MatchedCount => _session.MatchedCount;
    public int TotalPairs => _session.TotalPairs;
    public int Mistakes => _session.Mistakes;
    public IReadOnlyList<MatchingOption?> FrontSlots => _session.FrontSlots;
    public IReadOnlyList<MatchingOption?> BackSlots => _session.BackSlots;
    public IReadOnlyCollection<Guid> MatchedCardIds => _session.MatchedCardIds;

    /// <summary>
    ///     Matches a frontside option against a backside option. A wrong match costs
    ///     <see cref="MatchingSession.WrongMatchPenalty" /> seconds on the clock.
    /// </summary>
    public MatchingResult Match(Guid frontCardId, Guid backCardId)
    {
        if (_session.IsFinished) return MatchingResult.Finished;

        if (!_session.ContainsFront(frontCardId) || !_session.ContainsBack(backCardId))
            throw new ArgumentException("Selected options are not part of this matching session.");

        if (_session.IsMatched(frontCardId)) return MatchingResult.AlreadyMatched;

        if (frontCardId != backCardId)
        {
            _session.RegisterMistake();
            return MatchingResult.Wrong;
        }

        _session.MarkMatched(frontCardId);
        if (_session.IsFinished)
        {
            LogFinished();
            return MatchingResult.Finished;
        }

        return MatchingResult.Correct;
    }

    public bool IsFinished()
    {
        if (_session.IsFinished) LogFinished();
        return _session.IsFinished;
    }

    private void LogFinished()
    {
        if (_finishLogged) return;

        _finishLogged = true;
        Logger.Info(
            "Matching session finished: {0}/{1} pairs matched, {2} mistakes, timed out={3}.",
            MatchedCount,
            TotalPairs,
            Mistakes,
            MatchedCount < TotalPairs);
    }
}
