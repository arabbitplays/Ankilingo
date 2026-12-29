using System;
using System.Linq;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.events;
using NLog;

namespace Ankilingo.Models.hard;

/// <summary>
///     Creates hard mode sessions from the cards with the most lapses in unlocked decks.
///     Card progress and lapse counts are never modified by this mode.
/// </summary>
public class HardModeService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    public const int MaxCardsPerSession = 10;

    private readonly CollectionService _collectionService;
    private readonly EventMessageQueue? _eventQueue;
    private readonly Random _random;

    public HardModeService(
        CollectionService collectionService,
        Random? random = null,
        EventMessageQueue? eventQueue = null)
    {
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _random = random ?? Random.Shared;
        _eventQueue = eventQueue;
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
        return new HardModeRunner(session, _eventQueue, onFinish);
    }

    /// <summary>
    ///     Builds a session from up to ten cards with the highest lapse count from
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
            .Take(MaxCardsPerSession)
            .ToArray();

        return cards.Length == 0 ? null : new HardModeSession(cards, _random);
    }
}
