using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.decks;

namespace Ankilingo.Models;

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
