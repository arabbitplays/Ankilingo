using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.decks;

public class Deck
{
    public Guid Id { get; }
    private string _name;
    private List<Card> _cards;

    public Deck(Guid id, string name)
    {
        Id = id;
        _name = name;
        _cards = new List<Card>();
    }

    public static Deck Create(string name)
    {
        return new Deck(Guid.NewGuid(), name);
    }

    public string Name => _name;

    public void SetName(string name)
    {
        _name = name;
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