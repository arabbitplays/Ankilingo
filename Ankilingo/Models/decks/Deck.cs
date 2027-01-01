using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.cards;

namespace Ankilingo.Models.collection;

public enum DeckState
{
    LOCKED,
    UNLOCKED
}

public class Deck
{
    private List<Card> _cards;

    public Deck(Guid id, string name, DeckState state = DeckState.LOCKED)
    {
        Id = id;
        Name = name;
        State = state;
        _cards = new List<Card>();
    }

    public Guid Id { get; }

    public string Name { get; private set; }

    public DeckState State { get; private set; }

    public IReadOnlyList<Card> Cards => _cards;

    public static Deck Create(string name)
    {
        return new Deck(Guid.NewGuid(), name);
    }

    public void SetName(string name)
    {
        Name = name;
    }

    public void Unlock()
    {
        State = DeckState.UNLOCKED;
    }

    public void AddCard(Card card)
    {
        _cards.Add(card);
    }

    public void SetCards(IEnumerable<Card> cards)
    {
        _cards = cards.ToList();
    }

    public int GetCardCount()
    {
        return _cards.Count;
    }
}