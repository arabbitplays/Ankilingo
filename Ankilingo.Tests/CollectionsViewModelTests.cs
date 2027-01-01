using System.Linq;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class CollectionsViewModelTests
{
    [Test]
    public void MainViewModel_PickerListsCollectionsAndSwitchesTheCurrentOne()
    {
        var stores = new InMemoryStores();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores);
        Collection spanish = service.CreateCollection("Spanish");
        stores.Upsert(Deck.Create("Verbs", spanish.Id));
        var viewModel = new MainViewModel(service, new ProgressService());

        Assert.That(viewModel.Collections.Select(option => option.Name),
            Is.EqualTo(new[] { Collection.DefaultName, "Spanish" }));
        Assert.That(viewModel.SelectedCollection?.Id, Is.EqualTo(Collection.DefaultId));

        CollectionOption[] optionsBefore = viewModel.Collections.ToArray();
        CollectionOption picked = viewModel.Collections.Single(option => option.Id == spanish.Id);
        viewModel.SelectedCollection = picked;

        Assert.That(service.CurrentCollectionId, Is.EqualTo(spanish.Id));
        // Rebuilding the list while the picker applies a choice clears the picker's text.
        Assert.That(viewModel.Collections, Is.EqualTo(optionsBefore).Using<CollectionOption>(ReferenceEquals));
        Assert.That(viewModel.SelectedCollection, Is.SameAs(picked));
        viewModel.ShowDecksCommand.Execute(null);
        var decks = (DeckMainViewModel)viewModel.CurrentViewModel;
        Assert.That(decks.Decks.Select(deck => deck.Name), Is.EqualTo(new[] { "Verbs" }));
    }

    [Test]
    public void MainViewModel_PickerFollowsCollectionsCreatedRenamedAndDeletedInTheManager()
    {
        var stores = new InMemoryStores();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores);
        var viewModel = new MainViewModel(service, new ProgressService());
        viewModel.ManageCollectionsCommand.Execute(null);
        var manager = (CollectionsViewModel)viewModel.CurrentViewModel;

        manager.NewCollectionName = "Spanish";
        manager.CreateCollectionCommand.Execute(null);
        CollectionItemViewModel spanish = manager.Collections.Single(item => item.Name == "Spanish");
        spanish.EditName = "Español";
        spanish.RenameCommand.Execute(null);

        Assert.That(viewModel.Collections.Select(option => option.Name),
            Is.EqualTo(new[] { Collection.DefaultName, "Español" }));

        viewModel.SelectedCollection = viewModel.Collections.Single(option => option.Name == "Español");
        Assert.That(viewModel.CurrentViewModel, Is.SameAs(manager), "The manager stays open after a switch.");

        CollectionItemViewModel current = manager.Collections.Single(item => item.IsCurrent);
        current.RequestDeleteCommand.Execute(null);
        current.DeleteConfirmationName = "Español";
        current.ConfirmDeleteCommand.Execute(null);

        Assert.That(viewModel.Collections.Select(option => option.Name), Is.EqualTo(new[] { Collection.DefaultName }));
        Assert.That(viewModel.SelectedCollection?.Id, Is.EqualTo(Collection.DefaultId));
    }

    [Test]
    public void ConfirmDelete_StaysDisabledUntilTheNameIsTyped()
    {
        var stores = new InMemoryStores();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores);
        service.CreateCollection("Spanish");
        var manager = new CollectionsViewModel(service);
        CollectionItemViewModel spanish = manager.Collections.Single(item => item.Name == "Spanish");

        spanish.RequestDeleteCommand.Execute(null);

        Assert.That(spanish.IsConfirmingDelete, Is.True);
        Assert.That(spanish.DeleteWarning, Does.Contain("cannot be undone"));
        Assert.That(spanish.ConfirmDeleteCommand.CanExecute(null), Is.False);
        spanish.DeleteConfirmationName = "spanish";
        Assert.That(spanish.ConfirmDeleteCommand.CanExecute(null), Is.False);
        spanish.DeleteConfirmationName = "Spanish";
        Assert.That(spanish.ConfirmDeleteCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void LastCollectionCannotBeDeleted()
    {
        var stores = new InMemoryStores();
        var manager = new CollectionsViewModel(TestServiceConfig.CreateCollectionService(stores));

        Assert.That(manager.Collections.Single().CanDelete, Is.False);
    }
}
