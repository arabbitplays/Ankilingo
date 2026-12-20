using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Ankilingo.ViewModels;

public partial class DeckMainViewModel : ViewModelBase
{
    private readonly CollectionService _collectionService;
    private readonly Action<Deck> _openDeck;

    public DeckMainViewModel() : this(new CollectionService(CreateDesignTimeCollection()), _ => { })
    {
    }

    public DeckMainViewModel(CollectionService collectionService, Action<Deck> openDeck)
    {
        _collectionService = collectionService;
        _openDeck = openDeck;
        Reload();
    }

    public void Refresh() => Reload();

    private void Reload()
    {
        Decks = _collectionService.LoadCollection().Decks
            .Select(deck => new DeckListItemViewModel(deck, _openDeck))
            .ToArray();
    }

    [ObservableProperty]
    public partial IReadOnlyList<DeckListItemViewModel> Decks { get; private set; } =
        Array.Empty<DeckListItemViewModel>();

    private static Collection CreateDesignTimeCollection()
    {
        var collection = new Collection();

        var languages = new Deck("Languages");
        languages.AddCard(CreateCard("Hello", "Hallo"));
        languages.AddCard(CreateCard("Goodbye", "Auf Wiedersehen"));
        collection.AddDeck(languages);

        var biology = new Deck("Biology");
        biology.AddCard(CreateCard("Cell", "The basic unit of life"));
        collection.AddDeck(biology);

        return collection;
    }

    private static Card CreateCard(string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), null, frontside, backside);
    }
}
