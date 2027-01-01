using System;
using Ankilingo.Models.collection;

namespace Ankilingo.ViewModels;

/// <summary>A selectable deck in the note editor.</summary>
public sealed class DeckOption
{
    public DeckOption(Deck deck)
    {
        Deck = deck ?? throw new ArgumentNullException(nameof(deck));
    }

    public Deck Deck { get; }

    public Guid Id => Deck.Id;

    public string DisplayName => DeckHierarchy.GetDisplayName(Deck.Name);

    public override string ToString() => DisplayName;
}
