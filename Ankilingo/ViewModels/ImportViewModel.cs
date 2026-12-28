using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.collection;
using Ankilingo.Models.notes;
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
    private AnkiImportData? _ankiImportData;

    public ImportViewModel()
    {
        StatusMessage = "Import preview.";
        ResultSummary = "Imported 12 cards and 6 notes; skipped 1 note and 0 cards across 2 decks.";
        HasResult = true;
    }

    public ImportViewModel(AnkiImporter? importer, Collection mainCollection, Action onCommitted, Action closeImport)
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

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyMappingsCommand))]
    public partial bool HasModels { get; private set; }

    public ObservableCollection<ImportModelMappingViewModel> Models { get; } = [];
    public NoteType[] AvailableNoteTypes { get; } = Enum.GetValues<NoteType>();

    public void Import(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            IsBusy = true;
            AnkiImportData data = _importer is null
                ? throw new InvalidOperationException("No importer is configured.")
                : _importer.Import(path);
            _ankiImportData = data;
            _importResult = null;
            Models.Clear();
            foreach (AnkiModel model in data.Models)
                Models.Add(new ImportModelMappingViewModel(model));

            HasModels = Models.Count > 0;
            ResultSummary = $"Loaded {data.Models.Count} models, {data.Notes.Count} notes, " +
                            $"and {data.Cards.Count} cards across {data.Decks.Count} decks.";
            HasResult = false;
            StatusMessage = "Map each model’s fields, then build the import preview.";
        }
        catch (Exception ex)
        {
            _importResult = null;
            _ankiImportData = null;
            Models.Clear();
            HasModels = false;
            HasResult = false;
            ResultSummary = string.Empty;
            StatusMessage = $"Import failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanApplyMappings))]
    private void ApplyMappings()
    {
        if (_importer is null || _ankiImportData is null)
            return;

        foreach (ImportModelMappingViewModel mapping in Models)
        {
            mapping.SourceModel.FrontField = mapping.FrontField;
            mapping.SourceModel.BackField = mapping.BackField;
            mapping.SourceModel.Type = mapping.Type;
        }

        _importResult = _importer.ApplyMappings(_ankiImportData);
        ResultSummary = $"Added {_importResult.addedCardCount} cards and {_importResult.addedNoteCount} notes; " +
                        $"found {_importResult.foundCardCount} cards and {_importResult.foundNoteCount} notes; " +
                        $"skipped {_importResult.SkippedCardCount} cards and {_importResult.SkippedNoteCount} notes " +
                        $"across {_importResult.Decks.Count} decks.";
        HasResult = true;
        HasModels = false;
        StatusMessage = "Import ready. Review the result before committing.";
    }

    [RelayCommand(CanExecute = nameof(CanCommit))]
    private void Commit()
    {
        if (_importResult is null || _importer is null || _mainCollection is null)
            return;

        _importer.CommitToCollection(_mainCollection, _importResult);
        _onCommitted?.Invoke();
        _closeImport?.Invoke();
    }

    [RelayCommand]
    private void Cancel() => _closeImport?.Invoke();

    private bool CanCommit() => _importResult is not null;

    private bool CanApplyMappings() => _ankiImportData is not null && Models.Count > 0 &&
        Models.All(model => model.FieldNames.Count > 0 &&
            model.FrontField is not null && model.BackField is not null &&
            model.FieldNames.Contains(model.FrontField) && model.FieldNames.Contains(model.BackField));
}

public partial class ImportModelMappingViewModel : ObservableObject
{
    public ImportModelMappingViewModel(AnkiModel sourceModel)
    {
        SourceModel = sourceModel;
        FrontField = sourceModel.FrontField;
        BackField = sourceModel.BackField;
        Type = sourceModel.Type;
    }

    public AnkiModel SourceModel { get; }
    public string Name => SourceModel.Name;
    public IReadOnlyList<string> FieldNames => SourceModel.Fields;
    public NoteType[] AvailableNoteTypes { get; } = Enum.GetValues<NoteType>();

    [ObservableProperty]
    public partial string? FrontField { get; set; }

    [ObservableProperty]
    public partial string? BackField { get; set; }

    [ObservableProperty]
    public partial NoteType Type { get; set; }
}
