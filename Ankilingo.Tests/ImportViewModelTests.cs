using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.collection;
using Ankilingo.ViewModels;
using NUnit.Framework;

namespace Ankilingo.Tests;

public class ImportViewModelTests
{
    [Test]
    public void Import_ShowsErrorAndDoesNotEnableCommit_WhenFileIsInvalid()
    {
        var stores = new InMemoryStores();
        var viewModel = new ImportViewModel(
            stores.CreateImporter(),
            new Collection(),
            () => { },
            () => { });

        viewModel.Import("this-file-does-not-exist.apkg");

        Assert.That(viewModel.HasResult, Is.False);
        Assert.That(viewModel.IsBusy, Is.False);
        Assert.That(viewModel.StatusMessage, Does.Contain("Import failed"));
        Assert.That(viewModel.CommitCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void MappingViewModel_DefaultsNotesToNoneAndExposesAllFieldsIncludingNone()
    {
        var sourceModel = new AnkiModel("m1", "Basic", ["Front", "Back", "Extra"]);
        var mapping = new ImportModelMappingViewModel(sourceModel);

        Assert.That(mapping.NotesField, Is.EqualTo(ImportModelMappingViewModel.NoFieldOption));
        Assert.That(mapping.SelectedNotesField, Is.Null);
        Assert.That(mapping.NotesFieldOptions,
            Is.EqualTo(new[] { ImportModelMappingViewModel.NoFieldOption, "Front", "Back", "Extra" }));

        mapping.NotesField = "Extra";

        Assert.That(mapping.SelectedNotesField, Is.EqualTo("Extra"));
    }
}
