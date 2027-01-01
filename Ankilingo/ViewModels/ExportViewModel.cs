using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Export;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class ExportViewModel : ViewModelBase
{
    private readonly NoteService? _noteService;
    private readonly Action? _closeExport;
    private readonly Action<int>? _onExported;

    public ExportViewModel()
    {
        Decks = Array.Empty<ExportDeckOptionViewModel>();
        StatusMessage = "Choose the decks to export and a CSV file path.";
    }

    public ExportViewModel(
        Collection collection,
        NoteService noteService,
        Action? closeExport = null,
        Action<int>? onExported = null)
    {
        ArgumentNullException.ThrowIfNull(collection);
        _noteService = noteService ?? throw new ArgumentNullException(nameof(noteService));
        _closeExport = closeExport;
        _onExported = onExported;
        Decks = collection.Decks
            .OrderBy(deck => DeckHierarchy.GetDisplayName(deck.Name), StringComparer.OrdinalIgnoreCase)
            .Select(deck => new ExportDeckOptionViewModel(deck))
            .ToArray();
        StatusMessage = "Choose the decks to export and a CSV file path.";
    }

    public IReadOnlyList<ExportDeckOptionViewModel> Decks { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial string ExportPath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    partial void OnErrorMessageChanged(string value) => OnPropertyChanged(nameof(HasError));

    [RelayCommand]
    private void SelectAllDecks()
    {
        foreach (ExportDeckOptionViewModel deck in Decks)
            deck.IsSelected = true;
    }

    [RelayCommand]
    private void ClearDeckSelection()
    {
        foreach (ExportDeckOptionViewModel deck in Decks)
            deck.IsSelected = false;
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private void Export()
    {
        string path = ExportPath.Trim();
        if (path.Length == 0)
        {
            ErrorMessage = "Choose a file path for the CSV export.";
            return;
        }

        try
        {
            (IReadOnlyList<Note> notes, IReadOnlyDictionary<Guid, string> deckNames) = CollectSelectedNotes();
            NoteCsvExporter.Export(path, notes, deckNames);
            ErrorMessage = string.Empty;
            StatusMessage = $"Exported {notes.Count} {(notes.Count == 1 ? "note" : "notes")} to {path}.";
            _onExported?.Invoke(notes.Count);
        }
        catch (Exception ex)
        {
            StatusMessage = string.Empty;
            ErrorMessage = $"Export failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void Back() => _closeExport?.Invoke();

    private bool CanExport() => !string.IsNullOrWhiteSpace(ExportPath);

    private (IReadOnlyList<Note> Notes, IReadOnlyDictionary<Guid, string> DeckNames) CollectSelectedNotes()
    {
        var notes = new List<Note>();
        var deckNames = new Dictionary<Guid, string>();
        if (_noteService is null)
            return (notes, deckNames);

        foreach (ExportDeckOptionViewModel option in Decks.Where(deck => deck.IsSelected))
        {
            foreach (Note deckNote in option.Deck.Notes)
            {
                if (deckNames.ContainsKey(deckNote.Id))
                    continue;

                Note note = _noteService.GetNote(deckNote.Id) ?? deckNote;
                notes.Add(note);
                deckNames[note.Id] = option.Deck.Name;
            }
        }

        return (notes, deckNames);
    }
}

public partial class ExportDeckOptionViewModel : ObservableObject
{
    public ExportDeckOptionViewModel(Deck deck)
    {
        Deck = deck ?? throw new ArgumentNullException(nameof(deck));
    }

    public Deck Deck { get; }

    public string DisplayName => DeckHierarchy.GetDisplayName(Deck.Name);

    public string CardCountText => Deck.GetCardCount() == 1
        ? "1 card"
        : $"{Deck.GetCardCount()} cards";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
