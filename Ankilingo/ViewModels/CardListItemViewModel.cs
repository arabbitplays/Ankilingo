using System;
using Ankilingo.Models.cards;
using Ankilingo.Models.progress;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public sealed class CardListItemViewModel : ViewModelBase
{
    public CardListItemViewModel(
        Card card,
        ProgressService progressService,
        Action<Card>? editNote = null,
        Action<Card>? deleteNote = null)
    {
        Card = card;
        Frontside = card.Frontside;
        Backside = card.Backside;
        Notes = card.Notes;
        Interval = IntervalHelper.Format(card.Progress, progressService);
        EditCommand = new RelayCommand(() => editNote?.Invoke(card));
        DeleteCommand = new RelayCommand(() => deleteNote?.Invoke(card));
    }

    public Card Card { get; }

    public IRelayCommand EditCommand { get; }

    public IRelayCommand DeleteCommand { get; }

    public string Frontside { get; }

    public string Backside { get; }

    public string Notes { get; }

    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    public string Interval { get; }
}
