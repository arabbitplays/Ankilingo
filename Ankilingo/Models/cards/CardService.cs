using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.backlog;

public class CardService
{
    private readonly TimeProvider _timeProvider;
    private readonly ICardStore _cardStore;

    public CardService(TimeProvider timeProvider, ICardStore cardStore)
    {
        _timeProvider = timeProvider;
        _cardStore = cardStore;
    }

    public void UpsertCard(Card card)
    {
        _cardStore.Upsert(card);
    }

    public void UpsertCards(IEnumerable<Card> cards)
    {
        foreach (var card in cards)
        {
            _cardStore.Upsert(card);
        }
    }

    public Backlog LoadBacklog()
    {
        Card[] cards = _cardStore.ReadAllDueBefore(_timeProvider.GetUtcNow()).ToArray();
        
        var backlog = new Backlog();
        backlog.AddCards(cards);
        
        return backlog;
    }

    public void DeleteCard(Guid id)
    {
        _cardStore.Delete(id);
    }

    public void RepeatCard(Card card, Progress newProgress)
    {
        // store new progress
    }
}
