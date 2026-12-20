using System.Collections.Generic;

namespace Ankilingo.Models.decks;

public class Deck
{
    private string _name;
    private List<Card> _cards;

    public Deck(string name)
    {
        _name = name;
        _cards = new List<Card>();
    }

    public string Name => _name;

    public IReadOnlyList<Card> Cards => _cards;

    public void AddCard(Card card)
    {
        _cards.Add(card);
    }

    public int GetCardCount()
    {
        return _cards.Count;
    }
}