using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;

namespace Ankilingo.Models.Modes.Matching;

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
    private readonly EventMessageQueue? _eventQueue;
    private readonly Func<int, int, int>? _onSessionFinished;
    private readonly Action<int>? _onHighscoreChanged;
    private readonly MatchingSession _session;
    private bool _finishPublished;
    private int _currentStreak;
    private int _longestStreak;

    public MatchingRunner(
        MatchingSession session,
        EventMessageQueue? eventQueue = null,
        Func<int, int, int>? onSessionFinished = null,
        int highscore = 0,
        Action<int>? onHighscoreChanged = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _eventQueue = eventQueue;
        _onSessionFinished = onSessionFinished;
        _onHighscoreChanged = onHighscoreChanged;
        Highscore = Math.Max(0, highscore);
    }

    public TimeSpan RemainingTime => _session.RemainingTime;
    public int MatchedCount => _session.MatchedCount;
    public int Highscore { get; private set; }
    public int TotalPairs => _session.TotalPairs;
    public int Mistakes => _session.Mistakes;
    public int CurrentStreak => _currentStreak;
    public int LongestStreak => _longestStreak;
    public int RewardCoinsGranted { get; private set; }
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
            _currentStreak = 0;
            _session.RegisterMistake();
            return MatchingResult.Wrong;
        }

        _session.MarkMatched(frontCardId);
        _currentStreak++;
        _longestStreak = Math.Max(_longestStreak, _currentStreak);
        UpdateHighscore();
        _eventQueue?.Publish(new MatchingPairMatched());
        if (_session.IsFinished)
        {
            PublishFinished();
            return MatchingResult.Finished;
        }

        return MatchingResult.Correct;
    }

    public bool IsFinished()
    {
        if (_session.IsFinished) PublishFinished();
        return _session.IsFinished;
    }

    public bool UsesAnyCard(IReadOnlyCollection<Guid> cardIds)
    {
        if (cardIds.Count == 0)
            return false;

        var ids = new HashSet<Guid>(cardIds);
        return _session.Pairs.Any(pair => ids.Contains(pair.CardId));
    }

    /// <summary>Updates card text in existing pairs by card id.</summary>
    public void UpdateCards(IEnumerable<Card> updatedCards)
    {
        ArgumentNullException.ThrowIfNull(updatedCards);
        foreach (Card card in updatedCards)
            _session.UpdateCard(card.Id, card.Frontside, card.Backside);
    }

    /// <summary>Removes deleted cards from this matching session.</summary>
    public void RemoveCards(IReadOnlyCollection<Guid> cardIds)
    {
        ArgumentNullException.ThrowIfNull(cardIds);
        _session.RemoveCards(cardIds);
        if (_session.IsComplete)
            PublishFinished();
    }

    private void UpdateHighscore()
    {
        if (MatchedCount <= Highscore) return;

        Highscore = MatchedCount;
        _onHighscoreChanged?.Invoke(Highscore);
    }

    private void PublishFinished()
    {
        if (_finishPublished) return;

        _finishPublished = true;
        RewardCoinsGranted = _onSessionFinished?.Invoke(MatchedCount, LongestStreak) ?? 0;
        _eventQueue?.Publish(new MatchingSessionFinished(MatchedCount, Mistakes, CurrentStreak, LongestStreak));
    }
}
