using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Scheduling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

/// <summary>
/// One visible row in the hierarchical deck list. A row can be a real deck,
/// a virtual folder created from a shared name prefix, or a real deck that also
/// has subdecks.
/// </summary>
public sealed partial class DeckTreeRowViewModel : ViewModelBase
{
    private readonly Action<DeckTreeRowViewModel> _expansionChanged;
    private readonly Action<Deck> _openDeck;
    private readonly Action<Deck>? _addNote;
    private readonly Action<Deck>? _editDeck;
    private readonly Action<Deck>? _deleteDeck;
    private readonly Guid _collectionId;
    private readonly TimeProvider _timeProvider;

    public DeckTreeRowViewModel(
        string name,
        string fullPath,
        int depth,
        Deck? deck,
        bool hasChildren,
        int subDeckCount,
        bool isExpanded,
        Action<DeckTreeRowViewModel> expansionChanged,
        Action<Deck> openDeck,
        ProgramOptions? options = null,
        TimeProvider? timeProvider = null,
        Action<Deck>? addNote = null,
        Action<Deck>? deleteDeck = null,
        Action<Deck>? editDeck = null,
        Guid? collectionId = null)
    {
        Name = name;
        FullPath = fullPath;
        Depth = depth;
        Deck = deck;
        HasChildren = hasChildren;
        SubDeckCount = subDeckCount;
        _isExpanded = isExpanded;
        _expansionChanged = expansionChanged;
        _openDeck = openDeck;
        _addNote = addNote;
        _editDeck = editDeck;
        _deleteDeck = deleteDeck;
        _collectionId = collectionId ?? deck?.CollectionId ?? Collection.DefaultId;
        ShowQueueCounts = options?.Debug ?? false;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>The real deck for this row, or null when the row is a prefix-only folder.</summary>
    public Deck? Deck { get; }

    /// <summary>Short name without any parent prefix.</summary>
    public string Name { get; }

    /// <summary>Canonical full path, stable across rebuilds.</summary>
    public string FullPath { get; }

    /// <summary>Tree depth used for indentation.</summary>
    public int Depth { get; }

    public bool HasChildren { get; }

    /// <summary>Number of real decks in the subtree (used for folder summaries).</summary>
    public int SubDeckCount { get; }

    /// <summary>Child rows in tree order; the list view binds to the flattened parent list.</summary>
    public List<DeckTreeRowViewModel> Children { get; } = new();

    public bool IsRealDeck => Deck is not null;

    public bool IsFolderOnly => Deck is null;

    public bool IsLeaf => !HasChildren;

    public string FolderSummary => $"{SubDeckCount} {(SubDeckCount == 1 ? "deck" : "decks")}";

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isConfirmingDelete;

    public string ChevronGlyph => HasChildren ? (IsExpanded ? "▼" : "▶") : string.Empty;

    public bool ShowDeleteAction => IsRealDeck && !IsConfirmingDelete;

    public bool ShowDeckMenu => IsRealDeck && !IsConfirmingDelete;

    partial void OnIsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(ChevronGlyph));
    }

    partial void OnIsConfirmingDeleteChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowDeleteAction));
        OnPropertyChanged(nameof(ShowDeckMenu));
    }

    public string CardCountText => Deck is null
        ? string.Empty
        : Deck.GetCardCount() == 1
            ? "1 card"
            : $"{Deck.GetCardCount()} cards";

    public bool IsUnlocked => Deck?.State == DeckState.UNLOCKED;

    public string StateIcon => Deck is null ? "📁" : IsUnlocked ? "🔓" : "🔒";

    public bool ShowQueueCounts { get; }

    public int DueReviewCount => Deck is null
        ? 0
        : Deck.Cards.Count(card =>
            card.Progress.State != ProgressState.UNTOUCHED &&
            card.DueUtc <= _timeProvider.GetUtcNow());

    public int UntouchedCount => Deck is null
        ? 0
        : Deck.Cards.Count(card => card.Progress.State == ProgressState.UNTOUCHED);

    public string QueueStatusText => $"Review: {DueReviewCount} | Untouched: {UntouchedCount}";

    [RelayCommand]
    private void ToggleExpand()
    {
        if (!HasChildren)
        {
            return;
        }

        IsExpanded = !IsExpanded;
        _expansionChanged(this);
    }

    [RelayCommand]
    private void OpenDeck()
    {
        if (Deck is not null)
        {
            _openDeck(Deck);
        }
        else if (HasChildren)
        {
            // A prefix-only folder has no deck to open, so the whole row toggles.
            ToggleExpand();
        }
    }

    [RelayCommand]
    private void AddNote()
    {
        if (_addNote is null)
            return;

        // Prefix-only folders have no real deck yet. Materialize a transient deck
        // for this path; it is persisted once the first note in it is created.
        Deck target = Deck ?? Deck.Create(FullPath, _collectionId);
        _addNote(target);
    }

    [RelayCommand]
    private void EditDeck()
    {
        if (Deck is not null)
            _editDeck?.Invoke(Deck);
    }

    [RelayCommand]
    private void DeleteDeck()
    {
        if (Deck is not null)
            IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void ConfirmDeleteDeck()
    {
        if (Deck is null)
            return;

        IsConfirmingDelete = false;
        _deleteDeck?.Invoke(Deck);
    }

    [RelayCommand]
    private void CancelDeleteDeck() => IsConfirmingDelete = false;
}
