using System;
using System.Collections.Generic;
using Ankilingo.Models.backlog;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Ankilingo.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    public MainViewModel()
    {
    }

    public MainViewModel(CardService cardService)
    {
        Backlog backlog = cardService.LoadBacklog();

        UntouchedCards = backlog.UntouchedCards;
        BacklogCards = backlog.BacklogCards;
        ReadyForRepeatCards = backlog.ReadyForRepeatCards;
    }

    [ObservableProperty]
    public partial IReadOnlyList<Card> UntouchedCards { get; private set; } = Array.Empty<Card>();

    [ObservableProperty]
    public partial IReadOnlyList<Card> BacklogCards { get; private set; } = Array.Empty<Card>();

    [ObservableProperty]
    public partial IReadOnlyCollection<Card> ReadyForRepeatCards { get; private set; } = Array.Empty<Card>();
}
