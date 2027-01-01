using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Decks;

namespace Ankilingo.Models.Collections;

public class Collection
{
    public static readonly Guid DefaultId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public const string DefaultName = "Default";

    private readonly List<Deck> _decks = new();

    public Collection() : this(DefaultId, DefaultName)
    {
    }

    public Collection(Guid id, string name)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Collection id cannot be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Collection name cannot be empty.", nameof(name));

        Id = id;
        Name = name.Trim();
    }

    public Guid Id { get; }

    public string Name { get; private set; }

    public IReadOnlyList<Deck> Decks => _decks;

    public static Collection Create(string name) => new(Guid.NewGuid(), name);

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Collection name cannot be empty.", nameof(name));

        Name = name.Trim();
    }

    public void AddDeck(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        if (deck.CollectionId != Id)
            throw new InvalidOperationException(
                $"Deck '{deck.Name}' belongs to collection {deck.CollectionId}, not {Id}.");

        if (_decks.All(existing => existing.Id != deck.Id))
            _decks.Add(deck);
    }

    public void Clear()
    {
        _decks.Clear();
    }
}
