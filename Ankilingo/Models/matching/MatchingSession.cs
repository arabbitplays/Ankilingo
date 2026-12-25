using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.matching;

/// <summary>
/// State of a matching game: a set of word pairs shown as two shuffled columns,
/// the pairs already matched so far, and the countdown clock.
/// </summary>
public class MatchingSession
{
    public static readonly TimeSpan DefaultWrongMatchPenalty = TimeSpan.FromSeconds(3);

    private readonly HashSet<Guid> _matchedCardIds = new();
    private readonly List<MatchingOption> _frontOptions;
    private readonly List<MatchingOption> _backOptions;
    private readonly TimeProvider _timeProvider;

    public MatchingSession(
        IReadOnlyList<MatchingPair> pairs,
        TimeSpan timeLimit,
        TimeProvider? timeProvider = null,
        Random? random = null,
        TimeSpan? wrongMatchPenalty = null)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        if (pairs.Count == 0)
        {
            throw new ArgumentException("A matching session needs at least one pair.", nameof(pairs));
        }

        if (pairs.Select(pair => pair.CardId).Distinct().Count() != pairs.Count)
        {
            throw new ArgumentException("Every pair must have a distinct card id.", nameof(pairs));
        }

        if (timeLimit <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeLimit), timeLimit, "Time limit must be positive.");
        }

        TimeSpan penalty = wrongMatchPenalty ?? DefaultWrongMatchPenalty;
        if (penalty < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(wrongMatchPenalty), penalty, "Penalty cannot be negative.");
        }

        Pairs = pairs.ToArray();
        TimeLimit = timeLimit;
        WrongMatchPenalty = penalty;
        _timeProvider = timeProvider ?? TimeProvider.System;
        StartedAtUtc = _timeProvider.GetUtcNow();

        Random rng = random ?? Random.Shared;
        _frontOptions = Shuffle(pairs.Select(pair => new MatchingOption(pair.CardId, pair.Frontside)), rng);
        _backOptions = Shuffle(pairs.Select(pair => new MatchingOption(pair.CardId, pair.Backside)), rng);
    }

    public IReadOnlyList<MatchingPair> Pairs { get; }
    public IReadOnlyList<MatchingOption> FrontOptions => _frontOptions;
    public IReadOnlyList<MatchingOption> BackOptions => _backOptions;
    public IReadOnlyCollection<Guid> MatchedCardIds => _matchedCardIds;

    public TimeSpan TimeLimit { get; }
    public TimeSpan WrongMatchPenalty { get; }
    public DateTimeOffset StartedAtUtc { get; }

    public int MatchedCount => _matchedCardIds.Count;
    public int Mistakes { get; private set; }
    public TimeSpan Penalty => TimeSpan.FromTicks((long)Mistakes * WrongMatchPenalty.Ticks);

    /// <summary>Time left on the clock, reduced by elapsed time and wrong-match penalties.</summary>
    public TimeSpan RemainingTime
    {
        get
        {
            TimeSpan remaining = TimeLimit - Penalty - (_timeProvider.GetUtcNow() - StartedAtUtc);
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    public bool IsComplete => _matchedCardIds.Count == Pairs.Count;
    public bool IsTimedOut => RemainingTime == TimeSpan.Zero;
    public bool IsFinished => IsComplete || IsTimedOut;

    public bool ContainsFront(Guid cardId) => _frontOptions.Any(option => option.CardId == cardId);

    public bool ContainsBack(Guid cardId) => _backOptions.Any(option => option.CardId == cardId);

    public bool IsMatched(Guid cardId) => _matchedCardIds.Contains(cardId);

    public void MarkMatched(Guid cardId) => _matchedCardIds.Add(cardId);

    public void RegisterMistake()
    {
        Mistakes++;
    }

    private static List<MatchingOption> Shuffle(IEnumerable<MatchingOption> options, Random random)
    {
        List<MatchingOption> shuffled = options.ToList();
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }

        return shuffled;
    }
}
