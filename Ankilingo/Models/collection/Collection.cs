using System.Collections.Generic;

namespace Ankilingo.Models.collection;

public class Collection
{
    private readonly List<Deck> _decks = new();
    public IReadOnlyList<Deck> Decks => _decks;

    public void AddDeck(Deck deck)
    {
        _decks.Add(deck);
    }

    public void Clear()
    {
        _decks.Clear();
    }
}