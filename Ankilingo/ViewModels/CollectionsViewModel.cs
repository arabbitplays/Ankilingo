using System;
using System.Collections.ObjectModel;
using System.Linq;
using Ankilingo.Models.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

/// <summary>Lists the collections and lets the user create, rename and delete them.</summary>
public partial class CollectionsViewModel : ViewModelBase
{
    private readonly CollectionService? _collectionService;
    private readonly Action? _onCollectionsChanged;
    private readonly Action? _onBack;

    public CollectionsViewModel()
    {
        Collections.Add(new CollectionItemViewModel("Default", deckCount: 3, isCurrent: true));
        Collections.Add(new CollectionItemViewModel("Spanish", deckCount: 1, isCurrent: false));
    }

    public CollectionsViewModel(
        CollectionService collectionService,
        Action? onCollectionsChanged = null,
        Action? onBack = null)
    {
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _onCollectionsChanged = onCollectionsChanged;
        _onBack = onBack;
        Reload();
    }

    public ObservableCollection<CollectionItemViewModel> Collections { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCollectionCommand))]
    public partial string NewCollectionName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;

    partial void OnNewCollectionNameChanged(string value) => ErrorMessage = string.Empty;

    /// <summary>Rebuilds the list from the store, such as after the current collection changed.</summary>
    public void Reload()
    {
        if (_collectionService is null)
            return;

        Guid currentId = _collectionService.CurrentCollectionId;
        var collections = _collectionService.GetCollections();
        bool canDelete = collections.Count > 1;

        Collections.Clear();
        foreach (Collection collection in collections)
        {
            Collections.Add(new CollectionItemViewModel(
                collection,
                _collectionService.GetDecks(collection.Id).Count,
                collection.Id == currentId,
                canDelete,
                _collectionService,
                OnItemChanged));
        }
    }

    private bool CanCreateCollection() => !string.IsNullOrWhiteSpace(NewCollectionName);

    [RelayCommand(CanExecute = nameof(CanCreateCollection))]
    private void CreateCollection()
    {
        if (_collectionService is null)
            return;

        if (!_collectionService.TryCreateCollection(NewCollectionName, out _, out string? error))
        {
            ErrorMessage = error;
            return;
        }

        NewCollectionName = string.Empty;
        OnItemChanged();
    }

    [RelayCommand]
    private void Back() => _onBack?.Invoke();

    private void OnItemChanged()
    {
        Reload();
        _onCollectionsChanged?.Invoke();
    }
}

/// <summary>One collection row: its name can be edited in place, and deleting it asks for the name.</summary>
public partial class CollectionItemViewModel : ObservableObject
{
    private readonly CollectionService? _collectionService;
    private readonly Action? _onChanged;

    /// <summary>Design-time row.</summary>
    public CollectionItemViewModel(string name, int deckCount, bool isCurrent)
    {
        Name = name;
        EditName = name;
        DeckCount = deckCount;
        IsCurrent = isCurrent;
        CanDelete = true;
    }

    public CollectionItemViewModel(
        Collection collection,
        int deckCount,
        bool isCurrent,
        bool canDelete,
        CollectionService collectionService,
        Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(collection);
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _onChanged = onChanged ?? throw new ArgumentNullException(nameof(onChanged));
        Id = collection.Id;
        Name = collection.Name;
        EditName = collection.Name;
        DeckCount = deckCount;
        IsCurrent = isCurrent;
        CanDelete = canDelete;
    }

    public Guid Id { get; }

    public string Name { get; }

    public int DeckCount { get; }

    public string DeckSummary => DeckCount == 1 ? "1 deck" : $"{DeckCount} decks";

    public bool IsCurrent { get; }

    public bool CanDelete { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnsavedName))]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand))]
    public partial string EditName { get; set; } = string.Empty;

    public bool HasUnsavedName => !string.Equals(EditName.Trim(), Name, StringComparison.Ordinal);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;

    [ObservableProperty]
    public partial bool IsConfirmingDelete { get; private set; }

    [ObservableProperty]
    public partial string DeleteWarning { get; private set; } = string.Empty;

    /// <summary>The user types the collection name here to unlock the delete button.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmDeleteCommand))]
    public partial string DeleteConfirmationName { get; set; } = string.Empty;

    partial void OnEditNameChanged(string value) => ErrorMessage = string.Empty;

    private bool CanRename() => HasUnsavedName;

    [RelayCommand(CanExecute = nameof(CanRename))]
    private void Rename()
    {
        if (_collectionService is null || _onChanged is null)
            return;

        if (!_collectionService.TryRenameCollection(Id, EditName, out string? error))
        {
            ErrorMessage = error;
            return;
        }

        _onChanged();
    }

    [RelayCommand]
    private void RequestDelete()
    {
        if (!CanDelete)
            return;

        DeleteWarning = BuildDeleteWarning();
        DeleteConfirmationName = string.Empty;
        ErrorMessage = string.Empty;
        IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        IsConfirmingDelete = false;
        DeleteConfirmationName = string.Empty;
    }

    private bool CanConfirmDelete() =>
        string.Equals(DeleteConfirmationName.Trim(), Name, StringComparison.Ordinal);

    [RelayCommand(CanExecute = nameof(CanConfirmDelete))]
    private void ConfirmDelete()
    {
        if (_collectionService is null || _onChanged is null || !CanConfirmDelete())
            return;

        if (!_collectionService.TryDeleteCollection(Id, out string? error))
        {
            ErrorMessage = error;
            IsConfirmingDelete = false;
            return;
        }

        _onChanged();
    }

    private string BuildDeleteWarning()
    {
        string contents = DeckSummary;
        if (_collectionService is not null)
        {
            Collection collection = _collectionService.LoadCollection(Id);
            int noteCount = collection.Decks.SelectMany(deck => deck.NoteIds).Distinct().Count();
            int cardCount = collection.Decks.SelectMany(deck => deck.Cards).DistinctBy(card => card.Id).Count();
            contents = $"{DeckSummary}, {Plural(noteCount, "note")} and {Plural(cardCount, "card")}";
        }

        string switchNote = IsCurrent ? " You will be switched to another collection." : string.Empty;
        return $"This permanently deletes \"{Name}\" with its {contents}, " +
               "including the learning progress and highscores of every account. " +
               $"This cannot be undone.{switchNote}";
    }

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
