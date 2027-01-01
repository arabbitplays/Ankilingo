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
    private ImportDeletionPlan? _deletionPlan;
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
    public partial bool HasDeletions { get; private set; }

    [ObservableProperty]
    public partial string DeletionWarning { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextCommand))]
    [NotifyCanExecuteChangedFor(nameof(BackCommand))]
    [NotifyCanExecuteChangedFor(nameof(CommitCommand))]
    public partial int CurrentStep { get; private set; }

    [ObservableProperty]
    public partial string LoadedFileName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasLoadedFile { get; private set; }

    [ObservableProperty]
    public partial string SourceSummary { get; private set; } = string.Empty;

    public ObservableCollection<ImportModelMappingViewModel> Models { get; } = [];
    public NoteType[] AvailableNoteTypes { get; } = Enum.GetValues<NoteType>();
    public bool IsFileStep => CurrentStep == 0;
    public bool IsMappingStep => CurrentStep == 1;
    public bool IsSummaryStep => CurrentStep == 2;
    public bool CanNavigateBack => CurrentStep > 0;
    public string StepHeading => CurrentStep switch
    {
        0 => "Step 1 of 3 · Choose package",
        1 => "Step 2 of 3 · Map models",
        _ => "Step 3 of 3 · Review import"
    };

    partial void OnCurrentStepChanged(int value)
    {
        OnPropertyChanged(nameof(IsFileStep));
        OnPropertyChanged(nameof(IsMappingStep));
        OnPropertyChanged(nameof(IsSummaryStep));
        OnPropertyChanged(nameof(CanNavigateBack));
        OnPropertyChanged(nameof(StepHeading));
    }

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
            _deletionPlan = null;
            HasDeletions = false;
            DeletionWarning = string.Empty;
            LoadedFileName = System.IO.Path.GetFileName(path);
            HasLoadedFile = true;
            Models.Clear();
            foreach (AnkiModel model in data.Models)
                Models.Add(new ImportModelMappingViewModel(model));

            SourceSummary = $"Found {data.Decks.Count} decks, {data.Notes.Count} notes, {data.Cards.Count} cards.";
            HasResult = false;
            StatusMessage = "Package loaded. Continue to map its models.";
            CurrentStep = 0;
            NextCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex)
        {
            _importResult = null;
            _ankiImportData = null;
            _deletionPlan = null;
            HasDeletions = false;
            DeletionWarning = string.Empty;
            Models.Clear();
            SourceSummary = string.Empty;
            LoadedFileName = string.Empty;
            HasLoadedFile = false;
            HasResult = false;
            ResultSummary = string.Empty;
            StatusMessage = $"Import failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next()
    {
        if (CurrentStep == 0)
        {
            CurrentStep = 1;
            return;
        }

        if (CurrentStep != 1 || _importer is null || _ankiImportData is null || !CanApplyMappings())
            return;

        foreach (ImportModelMappingViewModel mapping in Models)
        {
            mapping.SourceModel.FrontField = mapping.FrontField;
            mapping.SourceModel.BackField = mapping.BackField;
            mapping.SourceModel.NotesField = mapping.SelectedNotesField;
            mapping.SourceModel.Type = mapping.Type;
        }

        _importResult = _importer.ApplyMappings(_ankiImportData, _mainCollection?.Id);
        _deletionPlan = _mainCollection is null
            ? new ImportDeletionPlan([], [])
            : _importer.PlanDeletions(_mainCollection, _importResult);
        HasDeletions = _deletionPlan.CardCount > 0 || _deletionPlan.NoteCount > 0;
        DeletionWarning = $"Replacing matching decks will delete {_deletionPlan.CardCount} cards and " +
                          $"{_deletionPlan.NoteCount} notes omitted from the import. Notes are deleted only " +
                          "when no remaining cards reference them.";
        int replacedDeckCount = _importResult.Decks.Count(imported =>
            _mainCollection?.Decks.Any(existing => existing.Id == imported.Id) == true);
        int addedDeckCount = _importResult.Decks.Count - replacedDeckCount;
        int updatedNoteCount = _importResult.Notes.Count - _importResult.addedNoteCount;
        int updatedCardCount = _importResult.Cards.Count - _importResult.addedCardCount;
        ResultSummary = $"Found {_ankiImportData.Decks.Count} decks, {_ankiImportData.Notes.Count} notes, " +
                        $"{_ankiImportData.Cards.Count} cards.\n\nCommitting the import would…\n" +
                        $"Add {addedDeckCount} decks, {_importResult.addedNoteCount} notes, and {_importResult.addedCardCount} cards.\n" +
                        $"Replace {replacedDeckCount} decks, updating {updatedNoteCount} notes and {updatedCardCount} cards.\n" +
                        $"Delete {_deletionPlan.CardCount} cards and {_deletionPlan.NoteCount} notes.";
        HasResult = true;
        CurrentStep = 2;
        StatusMessage = "Review these changes before committing.";
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back()
    {
        if (CurrentStep > 0)
        {
            CurrentStep--;
            if (CurrentStep == 1)
                HasResult = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCommit))]
    private void Commit()
    {
        if (_importResult is null || _importer is null || _mainCollection is null)
            return;

        if (_deletionPlan is null)
            _importer.CommitToCollection(_mainCollection, _importResult);
        else
            _importer.CommitToCollection(_mainCollection, _importResult, _deletionPlan);
        _onCommitted?.Invoke();
        _closeImport?.Invoke();
    }

    [RelayCommand]
    private void Cancel() => _closeImport?.Invoke();

    private bool CanCommit() => _importResult is not null && CurrentStep == 2;

    private bool CanGoNext() => CurrentStep switch
    {
        0 => _ankiImportData is not null && Models.Count > 0,
        1 => CanApplyMappings(),
        _ => false
    };

    private bool CanGoBack() => CurrentStep > 0;

    private bool CanApplyMappings() => _ankiImportData is not null && Models.Count > 0 &&
        Models.All(model => model.FieldNames.Count > 0 &&
            model.FrontField is not null && model.BackField is not null &&
            model.FieldNames.Contains(model.FrontField) && model.FieldNames.Contains(model.BackField) &&
            model.NotesFieldOptions.Contains(model.NotesField ?? ImportModelMappingViewModel.NoFieldOption));
}

public partial class ImportModelMappingViewModel : ObservableObject
{
    public const string NoFieldOption = "(none)";

    public ImportModelMappingViewModel(AnkiModel sourceModel)
    {
        SourceModel = sourceModel;
        FrontField = sourceModel.FrontField;
        BackField = sourceModel.BackField;
        NotesField = sourceModel.NotesField ?? NoFieldOption;
        Type = sourceModel.Type;
    }

    public AnkiModel SourceModel { get; }
    public string Name => SourceModel.Name;
    public bool IsClozeModel => SourceModel.Name.Equals("Lückentext", StringComparison.OrdinalIgnoreCase);
    public IReadOnlyList<string> FieldNames => SourceModel.Fields;
    public IReadOnlyList<string> NotesFieldOptions => [NoFieldOption, .. SourceModel.Fields];
    public string? SelectedNotesField =>
        string.Equals(NotesField, NoFieldOption, StringComparison.Ordinal) ? null : NotesField;
    public NoteType[] AvailableNoteTypes { get; } = Enum.GetValues<NoteType>();

    [ObservableProperty]
    public partial string? FrontField { get; set; }

    [ObservableProperty]
    public partial string? BackField { get; set; }

    [ObservableProperty]
    public partial string? NotesField { get; set; }

    [ObservableProperty]
    public partial NoteType Type { get; set; }
}
