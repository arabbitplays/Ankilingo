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

    public DeckMainViewModel() : this(CreateDesignTimeCollection(), _ => { }, () => { })
    {
    }

    public DeckMainViewModel(CollectionService collectionService, Action<Deck> openDeck, Action? goBack = null)
    {
        _collectionService = collectionService;
        _openDeck = openDeck;
        _goBack = goBack ?? (() => { });
        Reload();
    }

    private DeckMainViewModel(Collection collection, Action<Deck> openDeck, Action goBack)
    {
        _openDeck = openDeck;
        _goBack = goBack;
        Decks = collection.Decks
            .Select(deck => new DeckListItemViewModel(deck, _openDeck))
            .ToArray();
    }

    public void Refresh() => Reload();

    private void Reload()
    {
        if (_collectionService is null)
        {
            return;
        }

        Decks = _collectionService.LoadCollection().Decks
            .Select(deck => new DeckListItemViewModel(deck, _openDeck))
            .ToArray();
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
