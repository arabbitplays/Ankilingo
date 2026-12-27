using Ankilingo.Models.cards;
using Ankilingo.Models.progress;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Ankilingo.ViewModels;

public sealed class CardListItemViewModel : ViewModelBase
{
    public CardListItemViewModel(Card card, ProgressService progressService)
    {
        Frontside = card.Frontside;
        Backside = card.Backside;
        Interval = IntervalHelper.Format(card.Progress, progressService);
    }

    public string Frontside { get; }

    public string Backside { get; }

    public string Interval { get; }
}
