using System;
using System.Windows.Input;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.progress;
using Ankilingo.ViewModels;
using NUnit.Framework;

namespace Ankilingo.Tests;

public class DeckViewModelsTests
{
    [Test]
    public void DeckMainViewModel_ListsDecksWithCardCounts()
    {
        var stores = new InMemoryStores();
        Collection collection = CreateCollection(stores, out _, out _);

        var viewModel = new DeckMainViewModel(new CollectionService(stores, stores), _ => { });

        Assert.That(viewModel.Decks, Has.Count.EqualTo(2));
        Assert.That(viewModel.Decks[0].Name, Is.EqualTo("Languages"));
        Assert.That(viewModel.Decks[0].CardCountText, Is.EqualTo("2 cards"));
        Assert.That(viewModel.Decks[1].CardCountText, Is.EqualTo("1 card"));
    }

    [Test]
    public void DeckViewModel_ShowsFrontBackAndInterval()
    {
        var deck = Deck.Create("Deck");
        deck.AddCard(CreateCard(new Progress(ProgressState.NEW, 0), "Question", "Answer"));
        deck.AddCard(CreateCard(Progress.Create(), "Untouched", "No interval yet"));

        var viewModel = new DeckViewModel(deck, new ProgressService(), () => { });

        Assert.That(viewModel.DeckName, Is.EqualTo("Deck"));
        Assert.That(viewModel.Cards, Has.Count.EqualTo(2));
        Assert.That(viewModel.Cards[0].Frontside, Is.EqualTo("Question"));
        Assert.That(viewModel.Cards[0].Backside, Is.EqualTo("Answer"));
        Assert.That(viewModel.Cards[0].Interval, Is.EqualTo("1 min"));
        Assert.That(viewModel.Cards[1].Interval, Is.EqualTo("—"));
    }

    [Test]
    public void MainViewModel_NavigatesBetweenDecksAndDeckList()
    {
        var stores = new InMemoryStores();
        Collection collection = CreateCollection(stores, out Deck firstDeck, out _);
        var viewModel = new MainViewModel(new CollectionService(stores, stores), new ProgressService(), stores.CreateImporter());

        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<DeckMainViewModel>());

        var decks = (DeckMainViewModel)viewModel.CurrentViewModel;
        ((ICommand)decks.Decks[0].OpenDeckCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<DeckViewModel>());
        Assert.That(((DeckViewModel)viewModel.CurrentViewModel).DeckName, Is.EqualTo(firstDeck.Name));

        var deck = (DeckViewModel)viewModel.CurrentViewModel;
        ((ICommand)deck.GoBackCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.SameAs(decks));
    }

    [Test]
    public void MainViewModel_OpensAndClosesImportPopup()
    {
        var stores = new InMemoryStores();
        var importer = stores.CreateImporter();
        var viewModel = new MainViewModel(new CollectionService(stores, stores), new ProgressService(), importer);

        Assert.That(viewModel.IsImportPopupOpen, Is.False);

        ((ICommand)viewModel.OpenImportCommand).Execute(null);

        Assert.That(viewModel.IsImportPopupOpen, Is.True);
        Assert.That(viewModel.ImportDialogViewModel, Is.Not.Null);

        ((ICommand)viewModel.ImportDialogViewModel.CancelCommand).Execute(null);

        Assert.That(viewModel.IsImportPopupOpen, Is.False);
    }

    private static Collection CreateCollection(InMemoryStores stores, out Deck firstDeck, out Deck secondDeck)
    {
        var collection = new Collection();

        firstDeck = Deck.Create("Languages");
        firstDeck.AddCard(CreateCard(Progress.Create(), "Hello", "Hallo"));
        firstDeck.AddCard(CreateCard(Progress.Create(), "Bye", "Tschüss"));
        stores.Upsert(firstDeck);
        collection.AddDeck(firstDeck);

        secondDeck = Deck.Create("Biology");
        secondDeck.AddCard(CreateCard(Progress.Create(), "Cell", "Basic unit"));
        stores.Upsert(secondDeck);
        collection.AddDeck(secondDeck);

        return collection;
    }

    private static Card CreateCard(Progress progress, string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), Guid.NewGuid(), progress, DateTimeOffset.UtcNow, frontside, backside);
    }
}
