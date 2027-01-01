using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Highscores;
using Ankilingo.Models.Modes.Session;
using Ankilingo.Models.Scheduling;
using NLog;

namespace Ankilingo.Models.Modes.Matching;

/// <summary>
///     Creates matching sessions from cards that are already learned and not due for review.
///     Card progress is never touched by this mode.
/// </summary>
public class MatchingService : ISessionSynchronizer
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    public const int VisiblePairsPerSession = 5;
    public const int MinPairsPerSession = 5;
    public static readonly TimeSpan DefaultTimeLimit = TimeSpan.FromSeconds(60);

    private readonly HashSet<MatchingRunner> _activeRunners = new();
    private readonly CollectionService _collectionService;
    private readonly EventMessageQueue _eventQueue;
    private readonly HighscoreService _highscoreService;
    private readonly Random _random;
    private readonly SessionRewardService _sessionRewardService;
    private readonly TimeProvider _timeProvider;

    public MatchingService(
        CollectionService collectionService,
        TimeProvider timeProvider,
        Random random,
        EventMessageQueue eventQueue,
        SessionRewardService sessionRewardService,
        HighscoreService highscoreService,
        SessionRegistry sessionRegistry)
    {
        ArgumentNullException.ThrowIfNull(sessionRegistry);
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
        _sessionRewardService = sessionRewardService ?? throw new ArgumentNullException(nameof(sessionRewardService));
        _highscoreService = highscoreService ?? throw new ArgumentNullException(nameof(highscoreService));
        sessionRegistry.Register(this);
    }

    /// <summary>
    ///     Creates a runner for a new matching session, or returns null when there are
    ///     not enough eligible cards. Card progress is never updated.
    /// </summary>
    public MatchingRunner? CreateMatchingRunner()
    {
        var session = CreateMatchingSession();
        if (session is null)
        {
            Logger.Info("Matching session could not start: fewer than {0} eligible pairs.", MinPairsPerSession);
            return null;
        }

        Logger.Info("Matching session started with {0} pairs.", session.TotalPairs);
        Guid collectionId = _collectionService.CurrentCollectionId;
        int highscore = _highscoreService.GetHighscore(collectionId, HighscoreService.MatchingGameId);
        var runner = new MatchingRunner(
            session,
            _eventQueue,
            (matchedPairs, longestStreak) => _sessionRewardService.AwardMatchingPairs(matchedPairs, longestStreak),
            highscore,
            score => _highscoreService.RecordHighscore(collectionId, HighscoreService.MatchingGameId, score));
        _activeRunners.Add(runner);
        return runner;
    }

    /// <summary>Stops synchronizing a runner once its game view has been closed.</summary>
    public void ReleaseRunner(MatchingRunner runner)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _activeRunners.Remove(runner);
    }

    public void DeleteCard(Guid cardId)
    {
        foreach (MatchingRunner runner in _activeRunners)
            runner.RemoveCards([cardId]);
    }

    public void EditCard(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        foreach (MatchingRunner runner in _activeRunners)
            runner.UpdateCards([card]);
    }

    /// <summary>
    ///     Picks eligible cards from unlocked decks and builds a matching session,
    ///     or returns null when there are not enough distinct, already-touched cards
    ///     with a future due date.
    /// </summary>
    public MatchingSession? CreateMatchingSession()
    {
        var collection = _collectionService.LoadCollection();
        var unlockedDecks = FindUnlockedDecks(collection);
        var now = _timeProvider.GetUtcNow();

        var candidates = unlockedDecks
            .SelectMany(deck => deck.Cards)
            .Where(card => card.Progress.State != ProgressState.UNTOUCHED && card.DueUtc > now)
            .ToArray();
        Shuffle(candidates);

        var seenFronts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBacks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pairs = new List<MatchingPair>();

        foreach (var card in candidates)
        {
            // Ambiguous words would make a pair impossible to identify unambiguously.
            if (string.Equals(card.Frontside, card.Backside, StringComparison.OrdinalIgnoreCase)) continue;

            if (seenFronts.Contains(card.Frontside) || seenBacks.Contains(card.Backside)) continue;

            seenFronts.Add(card.Frontside);
            seenBacks.Add(card.Backside);

            pairs.Add(MatchingPair.FromCard(card));
        }

        return pairs.Count >= MinPairsPerSession
            ? new MatchingSession(pairs, DefaultTimeLimit, _timeProvider, _random,
                visiblePairCount: VisiblePairsPerSession)
            : null;
    }

    private static Deck[] FindUnlockedDecks(Collection collection)
    {
        return collection.Decks.Where(deck => deck.State == DeckState.UNLOCKED).ToArray();
    }

    private void Shuffle(Card[] cards)
    {
        for (var i = cards.Length - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }
}
