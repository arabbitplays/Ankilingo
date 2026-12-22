using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.decks;

public enum DeckState
{
    LOCKED,
    UNLOCKED,
}

public class Deck
{
    public Guid Id { get; }
    private string _name;
    private DeckState _state;
    private List<Card> _cards;

    public Deck(Guid id, string name, DeckState state = DeckState.LOCKED)
    {
        Id = id;
        _name = name;
        _state = state;
        _cards = new List<Card>();
    }

    public static Deck Create(string name)
    {
        return new Deck(Guid.NewGuid(), name, DeckState.LOCKED);
    }

    public string Name => _name;

    public DeckState State => _state;

    public void SetName(string name)
    {
        _name = name;
    }

    public void Unlock()
    {
        _state = DeckState.UNLOCKED;
    }

    public IReadOnlyList<Card> Cards => _cards;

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