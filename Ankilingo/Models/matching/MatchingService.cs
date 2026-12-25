using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;

namespace Ankilingo.Models.matching;

/// <summary>
/// Creates matching sessions from cards that are already learned and not due for review.
/// Card progress is never touched by this mode.
/// </summary>
public class MatchingService
{
    public const int PairsPerSession = 5;
    public static readonly TimeSpan DefaultTimeLimit = TimeSpan.FromSeconds(30);

    private readonly CollectionService _collectionService;
    private readonly TimeProvider _timeProvider;
    private readonly Random _random;

    public MatchingService(
        CollectionService collectionService,
        TimeProvider? timeProvider = null,
        Random? random = null)
    {
        _collectionService = collectionService;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _random = random ?? Random.Shared;
    }

    public MatchingRunner CreateMatchingRunner()
    {
        MatchingSession session = CreateMatchingSession();
        return new MatchingRunner(session);
    }

    private MatchingSession CreateMatchingSession()
    {
        Collection collection = _collectionService.LoadCollection();
        Deck[] unlockedDecks = FindUnlockedDecks(collection);
        DateTimeOffset now = _timeProvider.GetUtcNow();

        Card[] candidates = unlockedDecks
            .SelectMany(deck => deck.Cards)
            .Where(card => card.Progress.State != ProgressState.UNTOUCHED && card.DueUtc > now)
            .ToArray();
        Shuffle(candidates);

        var seenFronts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBacks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pairs = new List<MatchingPair>(PairsPerSession);

        foreach (Card card in candidates)
        {
            // Ambiguous words would make a pair impossible to identify unambiguously.
            if (string.Equals(card.Frontside, card.Backside, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!seenFronts.Add(card.Frontside) || !seenBacks.Add(card.Backside))
            {
                continue;
            }

            pairs.Add(MatchingPair.FromCard(card));
            if (pairs.Count == PairsPerSession)
            {
                break;
            }
        }

        return new MatchingSession(pairs, DefaultTimeLimit, _timeProvider, _random);
    }

    private static Deck[] FindUnlockedDecks(Collection collection)
    {
        return collection.Decks.Where(deck => deck.State == DeckState.UNLOCKED).ToArray();
    }

    private void Shuffle(Card[] cards)
    {
        for (int i = cards.Length - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }
}
