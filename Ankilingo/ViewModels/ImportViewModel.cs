using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Notes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class ImportViewModel : ViewModelBase
{
    private readonly AnkiImporter? _ankiImporter;
    private readonly CsvImporter? _csvImporter;
    private readonly Collection? _mainCollection;
    private readonly Action? _onCommitted;
    private readonly Action? _closeImport;
    private IImporter? _activeImporter;
    private ImportResult? _importResult;
    private ImportDeletionPlan? _deletionPlan;
    private AnkiImportData? _ankiImportData;
    private CsvImportData? _csvImportData;

    public ImportViewModel()
    {
        StatusMessage = "Import preview.";
        ResultSummary = "Imported 12 cards and 6 notes; skipped 1 note and 0 cards across 2 decks.";
        HasResult = true;
    }

    public ImportViewModel(AnkiImporter? importer, Collection mainCollection, Action onCommitted, Action closeImport)
        : this(importer, null, mainCollection, onCommitted, closeImport)
    {
    }

    public ImportViewModel(
        AnkiImporter? ankiImporter,
        CsvImporter? csvImporter,
        Collection mainCollection,
        Action onCommitted,
        Action closeImport)
    {
        _ankiImporter = ankiImporter;
        _csvImporter = csvImporter;
        _mainCollection = mainCollection;
        _onCommitted = onCommitted;
        _closeImport = closeImport;
    }

    [ObservableProperty]
    public partial string StatusMessage { get; private set; } = "Choose an Anki package (.apkg) or a CSV file to import.";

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

    /// <summary>Whether the loaded file is a CSV file, which needs no model mapping step.</summary>
    [ObservableProperty]
    public partial bool IsCsvImport { get; private set; }

    public ObservableCollection<ImportModelMappingViewModel> Models { get; } = [];
    public NoteType[] AvailableNoteTypes { get; } = Enum.GetValues<NoteType>();
    public bool IsFileStep => CurrentStep == 0;
    public bool IsMappingStep => CurrentStep == 1;
    public bool IsSummaryStep => CurrentStep == 2;
    public bool CanNavigateBack => CurrentStep > 0;
    public string StepHeading => (IsCsvImport, CurrentStep) switch
    {
        (true, 0) => "Step 1 of 2 · Choose file",
        (true, _) => "Step 2 of 2 · Review import",
        (false, 0) => "Step 1 of 3 · Choose file",
        (false, 1) => "Step 2 of 3 · Map models",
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

    partial void OnIsCsvImportChanged(bool value) => OnPropertyChanged(nameof(StepHeading));

    /// <summary>Loads an Anki package or, for a <c>.csv</c> path, a CSV file.</summary>
    public void Import(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            IsBusy = true;
            ResetLoadedSource();
            if (IsCsvPath(path))
                LoadCsv(path);
            else
                LoadAnki(path);

            LoadedFileName = System.IO.Path.GetFileName(path);
            HasLoadedFile = true;
            CurrentStep = 0;
            NextCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex)
        {
            ResetLoadedSource();
            StatusMessage = $"Import failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static bool IsCsvPath(string path) =>
        string.Equals(System.IO.Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase);

    private void LoadAnki(string path)
    {
        AnkiImportData data = _ankiImporter is null
            ? throw new InvalidOperationException("No Anki importer is configured.")
            : _ankiImporter.Import(path);
        _ankiImportData = data;
        IsCsvImport = false;
        foreach (AnkiModel model in data.Models)
            Models.Add(new ImportModelMappingViewModel(model));

        SourceSummary = $"Found {data.Decks.Count} decks, {data.Notes.Count} notes, {data.Cards.Count} cards.";
        StatusMessage = "Package loaded. Continue to map its models.";
    }

    private void LoadCsv(string path)
    {
        CsvImportData data = _csvImporter is null
            ? throw new InvalidOperationException("No CSV importer is configured.")
            : _csvImporter.Load(path);
        _csvImportData = data;
        IsCsvImport = true;
        int withId = data.Rows.Count(row => row.Id is not null);
        SourceSummary = $"Found {data.Rows.Count} notes, {withId} of them with an ID.";
        StatusMessage = data.Rows.Count == 0
            ? "The CSV file contains no notes."
            : "CSV file loaded. Continue to review the import.";
    }

    private void ResetLoadedSource()
    {
        _activeImporter = null;
        _importResult = null;
        _deletionPlan = null;
        _ankiImportData = null;
        _csvImportData = null;
        IsCsvImport = false;
        HasDeletions = false;
        DeletionWarning = string.Empty;
        Models.Clear();
        SourceSummary = string.Empty;
        LoadedFileName = string.Empty;
        HasLoadedFile = false;
        HasResult = false;
        ResultSummary = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next()
    {
        try
        {
            if (CurrentStep == 0 && IsCsvImport)
            {
                if (_csvImporter is null || _csvImportData is null)
                    return;

                ImportResult result = _csvImporter.Map(_csvImportData, _mainCollection ?? new Collection());
                PrepareReview(_csvImporter, result, SourceSummary);
                return;
            }

            if (CurrentStep == 0)
            {
                CurrentStep = 1;
                return;
            }

            if (CurrentStep != 1 || _ankiImporter is null || _ankiImportData is null || !CanApplyMappings())
                return;

            foreach (ImportModelMappingViewModel mapping in Models)
            {
                mapping.SourceModel.FrontField = mapping.FrontField;
                mapping.SourceModel.BackField = mapping.BackField;
                mapping.SourceModel.NotesField = mapping.SelectedNotesField;
                mapping.SourceModel.Type = mapping.Type;
            }

            PrepareReview(
                _ankiImporter,
                _mainCollection is null
                    ? _ankiImporter.ApplyMappings(_ankiImportData)
                    : _ankiImporter.ApplyMappings(_ankiImportData, _mainCollection),
                $"Found {_ankiImportData.Decks.Count} decks, {_ankiImportData.Notes.Count} notes, " +
                $"{_ankiImportData.Cards.Count} cards.");
        }
        catch (ImportException ex)
        {
            StatusMessage = $"Import failed: {ex.Message}";
        }
    }

    /// <summary>Shared review step: every import path ends here with a mapped result.</summary>
    private void PrepareReview(IImporter importer, ImportResult result, string sourceSummary)
    {
        _activeImporter = importer;
        _importResult = result;
        _deletionPlan = _mainCollection is null
            ? new ImportDeletionPlan([], [])
            : importer.PlanDeletions(_mainCollection, result);
        HasDeletions = _deletionPlan.CardCount > 0 || _deletionPlan.NoteCount > 0;
        bool merges = result.DeckMode == DeckImportMode.Merge;
        DeletionWarning = merges
            ? $"Committing will delete {_deletionPlan.CardCount} cards that the updated notes no longer " +
              "generate, such as the reverse card of a note switched to one direction."
            : $"Replacing matching decks will delete {_deletionPlan.CardCount} cards and " +
              $"{_deletionPlan.NoteCount} notes omitted from the import. Notes are deleted only " +
              "when no remaining cards reference them.";
        int existingDeckCount = result.Decks.Count(imported =>
            _mainCollection?.Decks.Any(existing => existing.Id == imported.Id) == true);
        int addedDeckCount = result.Decks.Count - existingDeckCount;
        int updatedNoteCount = result.Notes.Count - result.addedNoteCount;
        int updatedCardCount = result.Cards.Count - result.addedCardCount;
        string skipped = result.SkippedNoteCount > 0 || result.SkippedCardCount > 0
            ? $"Skip {result.SkippedNoteCount} notes and {result.SkippedCardCount} cards that could not be mapped.\n"
            : string.Empty;
        ResultSummary = $"{sourceSummary}\n\nCommitting the import would…\n" +
                        $"Add {addedDeckCount} decks, {result.addedNoteCount} notes, and {result.addedCardCount} cards.\n" +
                        $"{(merges ? "Add to" : "Replace")} {existingDeckCount} decks, updating {updatedNoteCount} notes " +
                        $"and {updatedCardCount} cards{(merges ? " (their progress is kept)" : string.Empty)}.\n" +
                        skipped +
                        $"Delete {_deletionPlan.CardCount} cards and {_deletionPlan.NoteCount} notes.";
        HasResult = true;
        CurrentStep = 2;
        StatusMessage = "Review these changes before committing.";
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back()
    {
        if (CurrentStep == 0)
            return;

        CurrentStep = IsCsvImport ? 0 : CurrentStep - 1;
        if (CurrentStep < 2)
            HasResult = false;
    }

    [RelayCommand(CanExecute = nameof(CanCommit))]
    private void Commit()
    {
        if (_importResult is null || _activeImporter is null || _mainCollection is null)
            return;

        _activeImporter.CommitToCollection(
            _mainCollection,
            _importResult,
            _deletionPlan ?? _activeImporter.PlanDeletions(_mainCollection, _importResult));
        _onCommitted?.Invoke();
        _closeImport?.Invoke();
    }

    [RelayCommand]
    private void Cancel() => _closeImport?.Invoke();

    private bool CanCommit() => _importResult is not null && CurrentStep == 2;

    private bool CanGoNext() => CurrentStep switch
    {
        0 when IsCsvImport => _csvImportData is { Rows.Count: > 0 },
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
