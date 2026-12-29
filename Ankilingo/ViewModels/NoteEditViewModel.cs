using System;
using Ankilingo.Models.cards;
using Ankilingo.Models.notes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class NoteEditViewModel : ViewModelBase
{
    private readonly Card? _card;
    private readonly NoteService? _noteService;
    private readonly Action<Note>? _onSaved;
    private readonly Action? _onBack;
    private string _savedFrontside = string.Empty;
    private string _savedBackside = string.Empty;
    private string _savedNotes = string.Empty;

    public NoteEditViewModel()
    {
        Frontside = "Sample front";
        Backside = "Sample back";
        Notes = "Sample note";
        RememberSavedValues();
    }

    public NoteEditViewModel(
        Card card,
        Note? note,
        NoteService noteService,
        Action<Note>? onSaved,
        Action? onBack)
    {
        _card = card ?? throw new ArgumentNullException(nameof(card));
        _noteService = noteService ?? throw new ArgumentNullException(nameof(noteService));
        _onSaved = onSaved;
        _onBack = onBack;

        Frontside = note?.Frontside ?? card.Frontside;
        Backside = note?.Backside ?? card.Backside;
        Notes = note?.Notes ?? card.Notes;
        RememberSavedValues();
    }

    [ObservableProperty]
    public partial string Frontside { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Backside { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Notes { get; set; } = string.Empty;

    public bool HasUnsavedChanges =>
        !string.Equals(Frontside, _savedFrontside, StringComparison.Ordinal) ||
        !string.Equals(Backside, _savedBackside, StringComparison.Ordinal) ||
        !string.Equals(Notes, _savedNotes, StringComparison.Ordinal);

    public void Save()
    {
        if (_card is null || _noteService is null || !HasUnsavedChanges)
        {
            return;
        }

        Note saved = _noteService.UpdateNote(_card, Frontside, Backside, Notes);
        RememberSavedValues();
        _onSaved?.Invoke(saved);
    }

    [RelayCommand]
    private void Back()
    {
        Save();
        _onBack?.Invoke();
    }

    private void RememberSavedValues()
    {
        _savedFrontside = Frontside;
        _savedBackside = Backside;
        _savedNotes = Notes;
    }
}
