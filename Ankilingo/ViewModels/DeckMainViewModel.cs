using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.progress;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Ankilingo.ViewModels;

public partial class DeckMainViewModel : ViewModelBase
{
    private readonly CollectionService? _collectionService;
    private readonly Action<Deck> _openDeck;
    private readonly Action _goBack;
    private readonly ProgramOptions _programOptions;
    private readonly TimeProvider _timeProvider;

    public DeckMainViewModel() : this(CreateDesignTimeCollection(), _ => { }, () => { })
    {
    }

    public DeckMainViewModel(
        CollectionService collectionService,
        Action<Deck> openDeck,
        Action? goBack = null,
        ProgramOptions? programOptions = null,
        TimeProvider? timeProvider = null)
    {
        _collectionService = collectionService;
        _openDeck = openDeck;
        _goBack = goBack ?? (() => { });
        _programOptions = programOptions ?? new ProgramOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        Reload();
    }

    private DeckMainViewModel(Collection collection, Action<Deck> openDeck, Action goBack)
    {
        _openDeck = openDeck;
        _goBack = goBack;
        _programOptions = new ProgramOptions();
        _timeProvider = TimeProvider.System;
        Decks = collection.Decks
            .Select(CreateDeckItem)
            .ToArray();
    }

    public void Refresh() => Reload();

    public void Refresh(Collection collection)
    {
        Decks = collection.Decks
            .Select(CreateDeckItem)
            .ToArray();
    }

    private DeckListItemViewModel CreateDeckItem(Deck deck)
    {
        return new DeckListItemViewModel(deck, _openDeck, _programOptions, _timeProvider);
    }

    private void Reload()
    {
        if (_collectionService is null)
        {
            return;
        }

        Refresh(_collectionService.LoadCollection());
    }

    [ObservableProperty]
    public partial IReadOnlyList<DeckListItemViewModel> Decks { get; private set; } =
        Array.Empty<DeckListItemViewModel>();

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void GoBack() => _goBack();

    private static Collection CreateDesignTimeCollection()
    {
        var collection = new Collection();

        var languages = Deck.Create("Languages");
        languages.AddCard(CreateCard("Hello", "Hallo"));
        languages.AddCard(CreateCard("Goodbye", "Auf Wiedersehen"));
        collection.AddDeck(languages);

        var biology = Deck.Create("Biology");
        biology.AddCard(CreateCard("Cell", "The basic unit of life"));
        collection.AddDeck(biology);

        return collection;
    }

    private static Card CreateCard(string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), DateTimeOffset.UtcNow, frontside, backside);
    }
}
