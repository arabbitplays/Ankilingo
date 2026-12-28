using System;
using System.Linq;
using Ankilingo.Models.collection;
using Ankilingo.Models.progress;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public sealed partial class DeckListItemViewModel : ViewModelBase
{
    private readonly Action<Deck> _openDeck;
    private readonly TimeProvider _timeProvider;

    public DeckListItemViewModel(
        Deck deck,
        Action<Deck> openDeck,
        ProgramOptions? options = null,
        TimeProvider? timeProvider = null)
    {
        Deck = deck;
        _openDeck = openDeck;
        ShowQueueCounts = options?.Debug ?? false;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Deck Deck { get; }

    public string Name => Deck.Name;

    public string CardCountText => Deck.GetCardCount() == 1
        ? "1 card"
        : $"{Deck.GetCardCount()} cards";

    public bool IsUnlocked => Deck.State == DeckState.UNLOCKED;

    public string StateIcon => IsUnlocked ? "🔓" : "🔒";

    public bool ShowQueueCounts { get; }

    public int DueReviewCount => Deck.Cards.Count(card =>
        card.Progress.State != ProgressState.UNTOUCHED &&
        card.DueUtc <= _timeProvider.GetUtcNow());

    public int UntouchedCount => Deck.Cards.Count(card =>
        card.Progress.State == ProgressState.UNTOUCHED);

    public string QueueStatusText => $"Review: {DueReviewCount} | Untouched: {UntouchedCount}";

    [RelayCommand]
    private void OpenDeck() => _openDeck(Deck);
}
