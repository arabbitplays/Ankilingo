using System;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.collection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class ImportViewModel : ViewModelBase
{
    private readonly AnkiImporter? _importer;
    private readonly Collection? _mainCollection;
    private readonly Action? _onCommitted;
    private readonly Action? _closeImport;

    private ImportResult? _importResult;

    public ImportViewModel()
    {
        StatusMessage = "Import preview.";
        ResultSummary =
            "Imported 12 cards and 6 notes; skipped 1 note and 0 cards across 2 decks.";
        HasResult = true;
    }

    public ImportViewModel(
        AnkiImporter? importer,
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
            ImportResult result = _importer is null
                ? throw new InvalidOperationException("No importer is configured.")
                : _importer.Import(path);
            _importResult = result;
            ResultSummary =
                $"Added {result.addedCardCount} cards and {result.addedNoteCount} notes; " +
                $"found {result.foundCardCount} cards and {result.foundNoteCount} notes; " +
                $"skipped {result.SkippedCardCount} cards and {result.SkippedNoteCount} notes " +
                $"across {result.deckMap.Count} decks.";
            HasResult = true;
            StatusMessage = "Import ready. Review the result before committing.";
        }
        catch (Exception ex)
        {
            _importResult = null;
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
        if (_importResult is null || _importer is null || _mainCollection is null)
        {
            return;
        }

        _importer.CommitToCollection(_mainCollection, _importResult);
        _onCommitted?.Invoke();
        _closeImport?.Invoke();
    }

    [RelayCommand]
    private void Cancel() => _closeImport?.Invoke();

    private bool CanCommit() => _importResult is not null;
}
