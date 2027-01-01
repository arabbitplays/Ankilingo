using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.Modes.Matching;

/// <summary>
///     State of a matching game: a pool of pairs with a fixed number of visible slots.
///     Matched pairs leave slots open; when two slot-pairs are open they are refilled
///     together from the reserve so the grid stays steady.
/// </summary>
public class MatchingSession
{
    public const int DefaultVisiblePairCount = 5;
    public static readonly TimeSpan DefaultWrongMatchPenalty = TimeSpan.FromSeconds(3);

    private readonly List<MatchingPair> _allPairs;
    private readonly MatchingOption?[] _backSlots;
    private readonly MatchingOption?[] _frontSlots;
    private readonly HashSet<Guid> _matchedCardIds = new();
    private readonly Random _random;
    private readonly Queue<MatchingPair> _reserve;
    private readonly TimeProvider _timeProvider;

    public MatchingSession(
        IReadOnlyList<MatchingPair> pairs,
        TimeSpan timeLimit,
        TimeProvider? timeProvider = null,
        Random? random = null,
        TimeSpan? wrongMatchPenalty = null,
        int visiblePairCount = DefaultVisiblePairCount)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        if (pairs.Count == 0) throw new ArgumentException("A matching session needs at least one pair.", nameof(pairs));

        if (pairs.Select(pair => pair.CardId).Distinct().Count() != pairs.Count)
            throw new ArgumentException("Every pair must have a distinct card id.", nameof(pairs));

        if (timeLimit <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeLimit), timeLimit, "Time limit must be positive.");

        if (visiblePairCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(visiblePairCount), visiblePairCount,
                "Visible pair count must be positive.");

        var penalty = wrongMatchPenalty ?? DefaultWrongMatchPenalty;
        if (penalty < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(wrongMatchPenalty), penalty, "Penalty cannot be negative.");

        _allPairs = pairs.ToList();
        TimeLimit = timeLimit;
        WrongMatchPenalty = penalty;
        VisiblePairCount = Math.Min(visiblePairCount, _allPairs.Count);
        _timeProvider = timeProvider ?? TimeProvider.System;
        StartedAtUtc = _timeProvider.GetUtcNow();
        _random = random ?? Random.Shared;

        var shuffled = _allPairs.OrderBy(_ => _random.Next()).ToList();
        var initial = shuffled.Take(VisiblePairCount).ToList();
        _reserve = new Queue<MatchingPair>(shuffled.Skip(VisiblePairCount));

        _frontSlots = new MatchingOption?[VisiblePairCount];
        _backSlots = new MatchingOption?[VisiblePairCount];
        PlacePairs(initial);
    }

    public IReadOnlyList<MatchingPair> Pairs => _allPairs;
    public IReadOnlyList<MatchingOption?> FrontSlots => _frontSlots;
    public IReadOnlyList<MatchingOption?> BackSlots => _backSlots;
    public int VisiblePairCount { get; }
    public IReadOnlyCollection<Guid> MatchedCardIds => _matchedCardIds;

    public TimeSpan TimeLimit { get; }
    public TimeSpan WrongMatchPenalty { get; }
    public DateTimeOffset StartedAtUtc { get; }

    public int TotalPairs => _allPairs.Count;
    public int MatchedCount => _matchedCardIds.Count;
    public int Mistakes { get; private set; }
    public TimeSpan Penalty => TimeSpan.FromTicks(Mistakes * WrongMatchPenalty.Ticks);

    /// <summary>Time left on the clock, reduced by elapsed time and wrong-match penalties.</summary>
    public TimeSpan RemainingTime
    {
        get
        {
            var remaining = TimeLimit - Penalty - (_timeProvider.GetUtcNow() - StartedAtUtc);
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    public bool IsComplete => _matchedCardIds.Count == _allPairs.Count;
    public bool IsTimedOut => RemainingTime == TimeSpan.Zero;
    public bool IsFinished => IsComplete || IsTimedOut;

    public bool ContainsFront(Guid cardId)
    {
        return _frontSlots.Any(option => option?.CardId == cardId);
    }

    public bool ContainsBack(Guid cardId)
    {
        return _backSlots.Any(option => option?.CardId == cardId);
    }

    public bool IsMatched(Guid cardId)
    {
        return _matchedCardIds.Contains(cardId);
    }

    public void MarkMatched(Guid cardId)
    {
        if (!_matchedCardIds.Add(cardId)) return;

        var frontIndex = IndexOf(_frontSlots, cardId);
        var backIndex = IndexOf(_backSlots, cardId);
        if (frontIndex >= 0) _frontSlots[frontIndex] = null;

        if (backIndex >= 0) _backSlots[backIndex] = null;

        RefillEmptySlotsIfNeeded();
    }

    /// <summary>Updates the pair text for an existing card without changing its match state.</summary>
    public bool UpdateCard(Guid cardId, string frontside, string backside)
    {
        int pairIndex = _allPairs.FindIndex(pair => pair.CardId == cardId);
        if (pairIndex < 0)
            return false;

        MatchingPair updated = _allPairs[pairIndex] with
        {
            Frontside = frontside,
            Backside = backside
        };
        _allPairs[pairIndex] = updated;

        int frontIndex = IndexOf(_frontSlots, cardId);
        if (frontIndex >= 0)
            _frontSlots[frontIndex] = new MatchingOption(cardId, updated.Frontside);

        int backIndex = IndexOf(_backSlots, cardId);
        if (backIndex >= 0)
            _backSlots[backIndex] = new MatchingOption(cardId, updated.Backside);

        return true;
    }

    /// <summary>Removes deleted cards from pairs, slots and the reserve queue.</summary>
    public bool RemoveCards(IReadOnlyCollection<Guid> cardIds)
    {
        if (cardIds.Count == 0)
            return false;

        var ids = new HashSet<Guid>(cardIds);
        bool removedAny = _allPairs.RemoveAll(pair => ids.Contains(pair.CardId)) > 0;
        if (!removedAny)
            return false;

        _matchedCardIds.RemoveWhere(ids.Contains);
        for (int i = 0; i < _frontSlots.Length; i++)
            if (_frontSlots[i] is { } front && ids.Contains(front.CardId))
                _frontSlots[i] = null;

        for (int i = 0; i < _backSlots.Length; i++)
            if (_backSlots[i] is { } back && ids.Contains(back.CardId))
                _backSlots[i] = null;

        int reserveCount = _reserve.Count;
        for (int i = 0; i < reserveCount; i++)
        {
            MatchingPair pair = _reserve.Dequeue();
            if (!ids.Contains(pair.CardId))
                _reserve.Enqueue(pair);
        }

        RefillEmptySlots(1);
        return true;
    }

    public void RegisterMistake()
    {
        Mistakes++;
    }

    private void RefillEmptySlotsIfNeeded() => RefillEmptySlots(2);

    private void RefillEmptySlots(int minimumOpenPairs)
    {
        if (_reserve.Count == 0) return;

        var emptyFront = EmptyIndices(_frontSlots);
        var emptyBack = EmptyIndices(_backSlots);
        var openPairs = Math.Min(emptyFront.Count, emptyBack.Count);

        // During normal play only refill once two slot-pairs are open, and then fill
        // them in one go. Deletions may refill immediately with a minimum of one.
        if (openPairs < minimumOpenPairs) return;

        var toFill = Math.Min(openPairs, _reserve.Count);
        // Fill from the front of the empty-slot lists (stable positions), but randomize
        // which back slot receives which new pair.
        var targetBacks = emptyBack.Take(toFill).ToList();
        ShuffleIndices(targetBacks);

        for (var i = 0; i < toFill; i++)
        {
            var next = _reserve.Dequeue();
            _frontSlots[emptyFront[i]] = new MatchingOption(next.CardId, next.Frontside);
            _backSlots[targetBacks[i]] = new MatchingOption(next.CardId, next.Backside);
        }
    }

    private static List<int> EmptyIndices(MatchingOption?[] slots)
    {
        var indices = new List<int>();
        for (var i = 0; i < slots.Length; i++)
            if (slots[i] is null)
                indices.Add(i);

        return indices;
    }

    private void ShuffleIndices(List<int> values)
    {
        for (var i = values.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (values[i], values[j]) = (values[j], values[i]);
        }
    }

    private void PlacePairs(IReadOnlyList<MatchingPair> pairs)
    {
        var fronts = pairs.Select(pair => new MatchingOption(pair.CardId, pair.Frontside)).ToList();
        var backs = pairs.Select(pair => new MatchingOption(pair.CardId, pair.Backside)).ToList();
        Shuffle(fronts);
        Shuffle(backs);

        for (var i = 0; i < VisiblePairCount; i++)
        {
            _frontSlots[i] = i < fronts.Count ? fronts[i] : null;
            _backSlots[i] = i < backs.Count ? backs[i] : null;
        }
    }

    private void Shuffle(List<MatchingOption> options)
    {
        for (var i = options.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (options[i], options[j]) = (options[j], options[i]);
        }
    }

    private static int IndexOf(MatchingOption?[] slots, Guid cardId)
    {
        for (var i = 0; i < slots.Length; i++)
            if (slots[i]?.CardId == cardId)
                return i;

        return -1;
    }
}