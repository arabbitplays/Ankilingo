using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.ViewModels;
using NUnit.Framework;

namespace Ankilingo.Tests;

public class ImportViewModelTests
{
    [Test]
    public void Import_ShowsErrorAndDoesNotEnableCommit_WhenFileIsInvalid()
    {
        var viewModel = new ImportViewModel(
            new AnkiImporter(new ProgressService()),
            new Collection(),
            () => { },
            () => { });

        viewModel.Import("this-file-does-not-exist.apkg");

        Assert.That(viewModel.HasResult, Is.False);
        Assert.That(viewModel.IsBusy, Is.False);
        Assert.That(viewModel.StatusMessage, Does.Contain("Import failed"));
        Assert.That(viewModel.CommitCommand.CanExecute(null), Is.False);
    }
}
