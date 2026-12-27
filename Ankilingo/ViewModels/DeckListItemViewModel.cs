using System;
using Ankilingo.Models.collection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public sealed partial class DeckListItemViewModel : ViewModelBase
{
    private readonly Action<Deck> _openDeck;

    public DeckListItemViewModel(Deck deck, Action<Deck> openDeck)
    {
        Deck = deck;
        _openDeck = openDeck;
    }

    public Deck Deck { get; }

    public string Name => Deck.Name;

    public string CardCountText => Deck.GetCardCount() == 1
        ? "1 card"
        : $"{Deck.GetCardCount()} cards";

    public bool IsUnlocked => Deck.State == DeckState.UNLOCKED;

    public string StateText => IsUnlocked ? "Unlocked" : "Locked";

    [RelayCommand]
    private void OpenDeck() => _openDeck(Deck);
}
