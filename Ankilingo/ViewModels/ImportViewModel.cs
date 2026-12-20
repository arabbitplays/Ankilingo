using System;
using Ankilingo.Import;
using Ankilingo.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class ImportViewModel : ViewModelBase
{
    private readonly AnkiImporter _importer;
    private readonly Collection _mainCollection;
    private readonly Action _onCommitted;
    private readonly Action _closeImport;

    private Collection? _importedCollection;

    public ImportViewModel()
        : this(new AnkiImporter(new ProgressService()), new Collection(), () => { }, () => { })
    {
        StatusMessage = "Import preview.";
        ResultSummary =
            "Imported 12 cards and 6 notes; skipped 1 note and 0 cards across 2 decks.";
        HasResult = true;
    }

    public ImportViewModel(
        AnkiImporter importer,
        Collection mainCollection,
        Action onCommitted,
        Action closeImport)
    {
        _importer = importer;
        _mainCollection = mainCollection;
        _onCommitted = onCommitted;
        _closeImport = closeImport;
    }

    [ObservableProperty]
    public partial string StatusMessage { get; private set; } = "Choose an .apkg file to import.";

    [ObservableProperty]
    public partial string ResultSummary { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CommitCommand))]
    public partial bool HasResult { get; private set; }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    public void Import(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            IsBusy = true;
            (Collection collection, ImportResult result) = _importer.Import(path);
            _importedCollection = collection;
            ResultSummary =
                $"Imported {result.ImportedCardCount} cards and {result.ImportedNoteCount} notes; " +
                $"skipped {result.SkippedCardCount} cards and {result.SkippedNoteCount} notes " +
                $"across {collection.Decks.Count} decks.";
            HasResult = true;
            StatusMessage = "Import ready. Review the result before committing.";
        }
        catch (Exception ex)
        {
            _importedCollection = null;
            HasResult = false;
            ResultSummary = string.Empty;
            StatusMessage = $"Import failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCommit))]
    private void Commit()
    {
        if (_importedCollection is null)
        {
            return;
        }

        _importer.CommitToCollection(_mainCollection, _importedCollection);
        _onCommitted();
        _closeImport();
    }

    [RelayCommand]
    private void Cancel() => _closeImport();

    private bool CanCommit() => _importedCollection is not null;
}
