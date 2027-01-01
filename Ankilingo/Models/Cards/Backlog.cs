using System.Collections.Generic;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Models.Cards;

public class Backlog
{
    private readonly List<Card> _backlogCards = new();
    private readonly Queue<Card> _readyForRepeat = new();
    private readonly List<Card> _untouchedCards = new();

    public IReadOnlyList<Card> UntouchedCards => _untouchedCards;
    public IReadOnlyList<Card> BacklogCards => _backlogCards;
    public IReadOnlyCollection<Card> ReadyForRepeatCards => _readyForRepeat;

    public void AddCards(Card[] cards)
    {
        foreach (var card in cards)
            if (card.Progress.State == ProgressState.UNTOUCHED)
                _untouchedCards.Add(card);
            else
                _backlogCards.Add(card);
    }
}