using System;
using System.Linq;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.events;
using Ankilingo.Models.session;
using NLog;

namespace Ankilingo.Models.hard;

/// <summary>
///     Creates hard mode sessions from the cards with the most lapses in unlocked decks.
///     Card progress and lapse counts are never modified by this mode.
/// </summary>
public class HardModeService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    public const int CandidatePoolSize = 100;
    public const int MaxCardsPerSession = 10;

    private readonly CollectionService _collectionService;
    private readonly EventMessageQueue _eventQueue;
    private readonly Random _random;
    private readonly SessionRewardService _sessionRewardService;

    public HardModeService(
        CollectionService collectionService,
        Random random,
        EventMessageQueue eventQueue,
        SessionRewardService sessionRewardService)
    {
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
        _sessionRewardService = sessionRewardService ?? throw new ArgumentNullException(nameof(sessionRewardService));
    }

    /// <summary>
    ///     Creates a runner for a new hard mode session, or returns null when there are
    ///     no cards in unlocked decks.
    /// </summary>
    public HardModeRunner? CreateRunner(Action? onFinish = null)
    {
        HardModeSession? session = CreateSession();
        if (session is null)
        {
            Logger.Info("Hard mode session could not start: no cards in unlocked decks.");
            return null;
        }

        Logger.Info("Hard mode session started with {0} cards.", session.InitialCardCount);
        return new HardModeRunner(session, _eventQueue, () =>
        {
            int rewardCoins = _sessionRewardService.AwardHardModeSessionCompletion();
            onFinish?.Invoke();
            return rewardCoins;
        });
    }

    /// <summary>
    ///     Randomly selects up to ten cards from the 100 highest-lapse cards in
    ///     unlocked decks, or returns null when there are no unlocked cards.
    /// </summary>
    public HardModeSession? CreateSession()
    {
        Collection collection = _collectionService.LoadCollection();
        Card[] cards = collection.Decks
            .Where(deck => deck.State == DeckState.UNLOCKED)
            .SelectMany(deck => deck.Cards)
            .DistinctBy(card => card.Id)
            .OrderByDescending(card => card.Lapses)
            .Take(CandidatePoolSize)
            .ToArray();

        // Shuffle the candidate pool so each session samples from the same
        // highest-lapse group without always repeating the same cards.
        for (int i = cards.Length - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }

        cards = cards.Take(MaxCardsPerSession).ToArray();

        return cards.Length == 0 ? null : new HardModeSession(cards, _random);
    }
}
