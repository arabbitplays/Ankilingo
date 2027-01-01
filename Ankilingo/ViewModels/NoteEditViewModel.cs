using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NLog;

namespace Ankilingo.ViewModels;

public partial class NoteEditViewModel : ViewModelBase
{
    public const string NoteDeletedError =
        "This note was deleted, so your changes could not be saved. Press Back again to leave without them.";

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private readonly Card? _card;
    private readonly Deck? _deck;
    private readonly NoteService? _noteService;
    private readonly Action<Note>? _onSaved;
    private readonly Action? _onBack;
    private readonly bool _isCreating;
    private Guid? _savedDeckId;
    private NoteType _savedType = NoteType.Simple;
    private string _savedFrontside = string.Empty;
    private string _savedBackside = string.Empty;
    private string _savedNotes = string.Empty;

    public NoteEditViewModel()
    {
        AvailableDecks = Array.Empty<DeckOption>();
        Frontside = "Sample front";
        Backside = "Sample back";
        Notes = "Sample note";
        DeckName = "Sample Deck";
        RememberSavedValues();
    }

    public NoteEditViewModel(
        Card card,
        Note note,
        NoteService noteService,
        Action<Note>? onSaved,
        Action? onBack,
        Deck? deck = null)
    {
        _card = card ?? throw new ArgumentNullException(nameof(card));
        ArgumentNullException.ThrowIfNull(note);
        _noteService = noteService ?? throw new ArgumentNullException(nameof(noteService));
        _deck = deck ?? noteService.FindDeckForCard(card.Id);
        _onSaved = onSaved;
        _onBack = onBack;

        AvailableDecks = BuildDeckOptions(noteService, _deck);
        SelectedDeck = _deck is null
            ? null
            : AvailableDecks.FirstOrDefault(option => option.Id == _deck.Id);

        Type = note.Type;
        Frontside = note.Frontside;
        Backside = note.Backside;
        Notes = note.Notes;
        RememberSavedValues();
    }

    /// <summary>Creates a view model in creation mode for the given deck.</summary>
    public NoteEditViewModel(
        Deck deck,
        NoteService noteService,
        Action<Note>? onCreated,
        Action? onBack)
    {
        _deck = deck ?? throw new ArgumentNullException(nameof(deck));
        _noteService = noteService ?? throw new ArgumentNullException(nameof(noteService));
        _onSaved = onCreated;
        _onBack = onBack;
        _isCreating = true;

        AvailableDecks = BuildDeckOptions(noteService, deck);
        SelectedDeck = AvailableDecks.FirstOrDefault(option => option.Id == deck.Id);
        Type = NoteType.Simple;
        RememberSavedValues();
    }

    [ObservableProperty]
    public partial string Frontside { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Backside { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Notes { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSimpleType))]
    [NotifyPropertyChangedFor(nameof(IsBothDirectionsType))]
    public partial NoteType Type { get; set; } = NoteType.Simple;

    public IReadOnlyList<DeckOption> AvailableDecks { get; }

    [ObservableProperty]
    public partial DeckOption? SelectedDeck { get; set; }

    [ObservableProperty]
    public partial string DeckName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ConfirmationMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowConfirmation { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;

    public bool IsCreating => _isCreating;

    public bool IsEditing => !_isCreating;

    public string Title => IsCreating ? "Create Note" : "Edit Note";

    public bool IsSimpleType
    {
        get => Type == NoteType.Simple;
        set
        {
            if (value && Type != NoteType.Simple)
                Type = NoteType.Simple;
        }
    }

    public bool IsBothDirectionsType
    {
        get => Type == NoteType.BothDirections;
        set
        {
            if (value && Type != NoteType.BothDirections)
                Type = NoteType.BothDirections;
        }
    }

    public event Action? NoteCreated;

    public bool HasUnsavedChanges =>
        Type != _savedType ||
        (SelectedDeck?.Id ?? _deck?.Id) != _savedDeckId ||
        !string.Equals(Frontside, _savedFrontside, StringComparison.Ordinal) ||
        !string.Equals(Backside, _savedBackside, StringComparison.Ordinal) ||
        !string.Equals(Notes, _savedNotes, StringComparison.Ordinal);

    partial void OnSelectedDeckChanged(DeckOption? value)
    {
        DeckName = value?.DisplayName ?? string.Empty;
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    partial void OnFrontsideChanged(string value) => OnPropertyChanged(nameof(HasUnsavedChanges));

    partial void OnBacksideChanged(string value) => OnPropertyChanged(nameof(HasUnsavedChanges));

    partial void OnNotesChanged(string value) => OnPropertyChanged(nameof(HasUnsavedChanges));

    partial void OnTypeChanged(NoteType value)
    {
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    /// <summary>
    ///     Saves unsaved changes. Returns false, and shows <see cref="ErrorMessage" />, when the
    ///     note was deleted meanwhile; the changes are then dropped, so leaving again succeeds.
    /// </summary>
    public bool Save()
    {
        if (_isCreating || _card is null || _noteService is null || !HasUnsavedChanges)
            return true;

        if (_noteService.GetNote(_card.NoteId) is null)
        {
            Logger.Warn("Changes to note {0} were not saved: the note was deleted.", _card.NoteId);
            ErrorMessage = NoteDeletedError;
            RememberSavedValues();
            return false;
        }

        Deck? targetDeck = SelectedDeck?.Deck ?? _deck;
        if (targetDeck is not null && targetDeck.Id != _savedDeckId)
            _noteService.MoveNoteToDeck(_card.NoteId, targetDeck);
        NoteUpdateResult result = _noteService.ApplyNoteUpdate(
            _card,
            Frontside,
            Backside,
            Notes,
            Type,
            targetDeck);
        RememberSavedValues();
        _onSaved?.Invoke(result.Note);
        return true;
    }

    /// <summary>Commits pending changes once the user leaves the editor. Returns false when they could not be saved.</summary>
    public bool Leave() => _isCreating || Save();

    /// <summary>Saves and goes back; stays, showing the error, when the changes could not be saved.</summary>
    [RelayCommand]
    private void Back()
    {
        if (!Leave())
            return;

        _onBack?.Invoke();
    }

    [RelayCommand]
    private void Create()
    {
        Deck? targetDeck = SelectedDeck?.Deck ?? _deck;
        if (!_isCreating || _noteService is null || targetDeck is null)
            return;

        Note created = _noteService.CreateNote(targetDeck, Frontside, Backside, Type, Notes);
        _onSaved?.Invoke(created);

        Frontside = string.Empty;
        Backside = string.Empty;
        Notes = string.Empty;
        Type = NoteType.Simple;
        RememberSavedValues();

        ConfirmationMessage = "Note created!";
        ShowConfirmation = true;
        NoteCreated?.Invoke();
    }

    private static IReadOnlyList<DeckOption> BuildDeckOptions(NoteService noteService, Deck? currentDeck)
    {
        var decks = noteService.GetDecks().ToList();
        if (currentDeck is not null && decks.All(deck => deck.Id != currentDeck.Id))
            decks.Insert(0, currentDeck);

        return decks.Select(deck => new DeckOption(deck)).ToArray();
    }

    private void RememberSavedValues()
    {
        _savedFrontside = Frontside;
        _savedBackside = Backside;
        _savedNotes = Notes;
        _savedType = Type;
        _savedDeckId = SelectedDeck?.Id ?? _deck?.Id;
    }
}
