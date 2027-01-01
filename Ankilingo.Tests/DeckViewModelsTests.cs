using System.Linq;
using System.Windows.Input;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class DeckViewModelsTests
{
    [Test]
    public void DeckService_CreateDeck_StartsLocked()
    {
        var stores = new InMemoryStores();
        DeckService deckService = TestServiceConfig.CreateDeckService(stores);

        Deck deck = deckService.CreateDeck("Own deck");

        Assert.That(deck.State, Is.EqualTo(DeckState.LOCKED));
        Assert.That(stores.Decks[deck.Id].State, Is.EqualTo(DeckState.LOCKED));
    }

    [Test]
    public void DeckMainViewModel_ListsDecksWithCardCounts()
    {
        var stores = new InMemoryStores();
        Collection collection = CreateCollection(stores, out _, out _);

        var viewModel = new DeckMainViewModel(TestServiceConfig.CreateCollectionService(stores), _ => { });

        Assert.That(viewModel.Decks, Has.Count.EqualTo(2));

        // Top-level decks are sorted lexicographically, so Biology precedes Languages.
        Assert.That(viewModel.Decks.Select(deck => deck.Name), Is.EqualTo(new[] { "Biology", "Languages" }));

        DeckTreeRowViewModel languages = viewModel.Decks.Single(deck => deck.Name == "Languages");
        Assert.That(languages.CardCountText, Is.EqualTo("2 cards"));

        DeckTreeRowViewModel biology = viewModel.Decks.Single(deck => deck.Name == "Biology");
        Assert.That(biology.CardCountText, Is.EqualTo("1 card"));
    }

    [Test]
    public void DeckMainViewModel_BuildsSortedHierarchyWithShortNamesAndFolders()
    {
        var stores = new InMemoryStores();

        var parent = Deck.Create("Universo.ele A1");
        var unidad1 = Deck.Create("Universo.ele A1\x1fUnidad 1");
        var unidad10 = Deck.Create("Universo.ele A1\x1fUnidad 10");
        var unidad2 = Deck.Create("Universo.ele A1\x1fUnidad 2");
        var other = Deck.Create("Sp. Duoligo Sec. 1\x1fUnit 1");
        var topLevel = Deck.Create("Chile");
        foreach (Deck deck in new[] { parent, unidad1, unidad10, unidad2, other, topLevel })
        {
            stores.Upsert(deck);
        }

        var viewModel = new DeckMainViewModel(TestServiceConfig.CreateCollectionService(stores), _ => { });

        // Top level is lexicographically sorted and the hierarchical path is grouped
        // under a virtual folder.
        Assert.That(
            viewModel.Decks.Select(row => row.Name).Take(2),
            Is.EqualTo(new[] { "Chile", "Sp. Duoligo Sec. 1" }));

        DeckTreeRowViewModel universo = viewModel.Decks.Single(row => row.FullPath == "Universo.ele A1");
        Assert.That(universo.IsRealDeck, Is.True);
        Assert.That(universo.HasChildren, Is.True);
        Assert.That(universo.CardCountText, Is.EqualTo("0 cards"));

        // Expanded by default: children show only their short names and are sorted
        // lexicographically (so "Unidad 10" precedes "Unidad 2").
        List<DeckTreeRowViewModel> children = viewModel.Decks
            .SkipWhile(row => !ReferenceEquals(row, universo))
            .Skip(1)
            .Take(3)
            .ToList();
        Assert.That(children.Select(row => row.Name), Is.EqualTo(new[] { "Unidad 1", "Unidad 10", "Unidad 2" }));
        Assert.That(children.All(row => row.Depth == 1), Is.True);

        // The hierarchical separator is parsed into the same tree.
        Assert.That(viewModel.Decks.Any(row => row.Name == "Unit 1"), Is.True);

        // Collapsing a parent hides its descendants but keeps the parent row.
        ((ICommand)universo.ToggleExpandCommand).Execute(null);
        Assert.That(viewModel.Decks.Contains(universo), Is.True);
        Assert.That(
            viewModel.Decks.Any(row => row.FullPath.StartsWith("Universo.ele A1\x1f", StringComparison.Ordinal)),
            Is.False);

        // Expanding again restores the children.
        ((ICommand)universo.ToggleExpandCommand).Execute(null);
        Assert.That(viewModel.Decks.Any(row => row.Name == "Unidad 2"), Is.True);
    }

    [Test]
    public void DeckMainViewModel_DebugMode_ShowsDueAndUntouchedCountsPerDeck()
    {
        var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
        var stores = new InMemoryStores();
        var collection = new Collection();
        var deck = Deck.Create("Languages");
        stores.AddCardToDeck(deck, new Card(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 2), now.AddMinutes(-1), "Due", "Back"));
        stores.AddCardToDeck(deck, new Card(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.NEW, 2), now.AddDays(1), "Future", "Back"));
        stores.AddCardToDeck(deck, new Card(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), now, "Untouched", "Back"));
        stores.Upsert(deck);
        collection.AddDeck(deck);

        var viewModel = new DeckMainViewModel(
            TestServiceConfig.CreateCollectionService(stores),
            _ => { },
            programOptions: new ProgramOptions { Debug = true },
            timeProvider: new FixedTimeProvider(now));

        Assert.That(viewModel.Decks[0].ShowQueueCounts, Is.True);
        Assert.That(viewModel.Decks[0].DueReviewCount, Is.EqualTo(1));
        Assert.That(viewModel.Decks[0].UntouchedCount, Is.EqualTo(1));
        Assert.That(viewModel.Decks[0].QueueStatusText, Is.EqualTo("Review: 1 | Untouched: 1"));

        var normalViewModel = new DeckMainViewModel(TestServiceConfig.CreateCollectionService(stores), _ => { });
        Assert.That(normalViewModel.Decks[0].ShowQueueCounts, Is.False);
    }

    [Test]
    public void DeckViewModel_ShowsFrontBackAndInterval()
    {
        var deck = Deck.Create("Deck");
        AddCardToDeck(deck, CreateCard(new Progress(ProgressState.NEW, 0), "Question", "Answer"));
        AddCardToDeck(deck, CreateCard(Progress.Create(), "Untouched", "No interval yet"));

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
        var viewModel = new MainViewModel(TestServiceConfig.CreateCollectionService(stores), new ProgressService(), stores.CreateImporter());

        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<DeckMainViewModel>());

        var decks = (DeckMainViewModel)viewModel.CurrentViewModel;
        DeckTreeRowViewModel languagesRow = decks.Decks.Single(row => row.Name == "Languages");
        ((ICommand)languagesRow.OpenDeckCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<DeckViewModel>());
        Assert.That(((DeckViewModel)viewModel.CurrentViewModel).DeckName, Is.EqualTo(firstDeck.Name));

        var deck = (DeckViewModel)viewModel.CurrentViewModel;
        ((ICommand)deck.GoBackCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.SameAs(decks));
    }

    [Test]
    public void MainViewModel_OpensImportViewAndReturnsToDeckList()
    {
        var stores = new InMemoryStores();
        var importer = stores.CreateImporter();
        var viewModel = new MainViewModel(TestServiceConfig.CreateCollectionService(stores), new ProgressService(), importer);

        Assert.That(viewModel.IsImportPopupOpen, Is.False);

        ((ICommand)viewModel.OpenImportCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<ImportViewModel>());
        Assert.That(viewModel.ImportDialogViewModel, Is.Not.Null);

        ((ICommand)viewModel.ImportDialogViewModel.CancelCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<DeckMainViewModel>());
    }

    private static Collection CreateCollection(InMemoryStores stores, out Deck firstDeck, out Deck secondDeck)
    {
        var collection = new Collection();

        firstDeck = Deck.Create("Languages");
        stores.AddCardToDeck(firstDeck, CreateCard(Progress.Create(), "Hello", "Hallo"));
        stores.AddCardToDeck(firstDeck, CreateCard(Progress.Create(), "Bye", "Tschüss"));
        stores.Upsert(firstDeck);
        collection.AddDeck(firstDeck);

        secondDeck = Deck.Create("Biology");
        stores.AddCardToDeck(secondDeck, CreateCard(Progress.Create(), "Cell", "Basic unit"));
        stores.Upsert(secondDeck);
        collection.AddDeck(secondDeck);

        return collection;
    }

    private static Card CreateCard(Progress progress, string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), Guid.NewGuid(), progress, DateTimeOffset.UtcNow, frontside, backside);
    }

    private static void AddCardToDeck(Deck deck, Card card)
    {
        var note = new Note(card.NoteId, card.Frontside, card.Backside);
        note.AddCard(card);
        deck.AddNote(note);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
