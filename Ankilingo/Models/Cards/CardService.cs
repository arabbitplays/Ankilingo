using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Models.Cards;

/// <summary>
///     Card operations for the logged-in account. The injected <see cref="ICardStore" /> is
///     account-scoped, so progress read and written here always belongs to that account.
/// </summary>
public class CardService
{
    private readonly ICardStore _cardStore;
    private readonly TimeProvider _timeProvider;

    public CardService(TimeProvider timeProvider, ICardStore cardStore)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _cardStore = cardStore ?? throw new ArgumentNullException(nameof(cardStore));
    }

    public void UpsertCard(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        _cardStore.Upsert(card);
    }

    public void UpsertCards(IEnumerable<Card> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        foreach (var card in cards) UpsertCard(card);
    }

    public Backlog LoadBacklog()
    {
        var cards = _cardStore.ReadAllDueBefore(_timeProvider.GetUtcNow()).ToArray();

        var backlog = new Backlog();
        backlog.AddCards(cards);

        return backlog;
    }

    /// <summary>The cards with the given ids that still exist, by id.</summary>
    public IReadOnlyDictionary<Guid, Card> GetCards(IReadOnlyCollection<Guid> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var cards = new Dictionary<Guid, Card>();
        foreach (Guid id in ids)
        {
            if (_cardStore.Read(id) is { } card)
                cards[id] = card;
        }

        return cards;
    }

    public void DeleteCard(Guid id)
    {
        _cardStore.Delete(id);
    }

    public void RepeatCard(Card card, Progress newProgress)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(newProgress);

        UpsertCard(card.WithProgress(newProgress, _timeProvider.GetUtcNow()));
    }
}
