using System;
using Ankilingo.Models.collection;

namespace Ankilingo.ViewModels;

/// <summary>A selectable parent for a deck, including the root option.</summary>
public sealed class ParentDeckOption
{
    public ParentDeckOption(Deck deck, string parentPath, string displayName)
    {
        Deck = deck ?? throw new ArgumentNullException(nameof(deck));
        ParentPath = parentPath ?? throw new ArgumentNullException(nameof(parentPath));
        DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
    }

    public ParentDeckOption(string? parentPath, string displayName)
    {
        ParentPath = parentPath;
        DisplayName = displayName;
    }

    public Deck? Deck { get; }

    public string? ParentPath { get; }

    public string DisplayName { get; }

    public bool IsRoot => ParentPath is null;

    public override string ToString() => DisplayName;
}
