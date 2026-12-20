using System;
using System.Windows.Input;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using Ankilingo.ViewModels;
using NUnit.Framework;

namespace Ankilingo.Tests;

public class DeckViewModelsTests
{
    [Test]
    public void DeckMainViewModel_ListsDecksWithCardCounts()
    {
        Collection collection = CreateCollection(out _, out _);

        var viewModel = new DeckMainViewModel(new CollectionService(collection), _ => { });

        Assert.That(viewModel.Decks, Has.Count.EqualTo(2));
        Assert.That(viewModel.Decks[0].Name, Is.EqualTo("Languages"));
        Assert.That(viewModel.Decks[0].CardCountText, Is.EqualTo("2 cards"));
        Assert.That(viewModel.Decks[1].CardCountText, Is.EqualTo("1 card"));
    }

    [Test]
    public void DeckViewModel_ShowsFrontBackAndInterval()
    {
        var deck = new Deck("Deck");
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
        Collection collection = CreateCollection(out Deck firstDeck, out _);
        var viewModel = new MainViewModel(new CollectionService(collection), new ProgressService());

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
        var importer = new AnkiImporter(new ProgressService());
        var viewModel = new MainViewModel(new CollectionService(new Collection()), new ProgressService(), importer);

        Assert.That(viewModel.IsImportPopupOpen, Is.False);

        ((ICommand)viewModel.OpenImportCommand).Execute(null);

        Assert.That(viewModel.IsImportPopupOpen, Is.True);
        Assert.That(viewModel.ImportDialogViewModel, Is.Not.Null);

        ((ICommand)viewModel.ImportDialogViewModel.CancelCommand).Execute(null);

        Assert.That(viewModel.IsImportPopupOpen, Is.False);
    }

    private static Collection CreateCollection(out Deck firstDeck, out Deck secondDeck)
    {
        var collection = new Collection();

        firstDeck = new Deck("Languages");
        firstDeck.AddCard(CreateCard(Progress.Create(), "Hello", "Hallo"));
        firstDeck.AddCard(CreateCard(Progress.Create(), "Bye", "Tschüss"));
        collection.AddDeck(firstDeck);

        secondDeck = new Deck("Biology");
        secondDeck.AddCard(CreateCard(Progress.Create(), "Cell", "Basic unit"));
        collection.AddDeck(secondDeck);

        return collection;
    }

    private static Card CreateCard(Progress progress, string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), Guid.NewGuid(), progress, null, frontside, backside);
    }
}
