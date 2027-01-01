using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Ankilingo.ViewModels;

public partial class DeckMainViewModel : ViewModelBase
{
    private readonly CollectionService? _collectionService;
    private readonly DeckService? _deckService;
    private readonly Action<Deck> _openDeck;
    private readonly Action<Deck>? _addNote;
    private readonly Action<Deck>? _editDeck;
    private readonly Action _goBack;
    private readonly ProgramOptions _programOptions;
    private readonly TimeProvider _timeProvider;

    // Paths the user collapsed; persisted across Refresh rebuilds.
    private readonly HashSet<string> _collapsedPaths = new(StringComparer.Ordinal);
    private List<DeckTreeRowViewModel> _roots = new();

    public DeckMainViewModel() : this(CreateDesignTimeCollection(), _ => { }, () => { })
    {
    }

    public DeckMainViewModel(
        CollectionService collectionService,
        Action<Deck> openDeck,
        Action? goBack = null,
        ProgramOptions? programOptions = null,
        TimeProvider? timeProvider = null,
        Action<Deck>? addNote = null,
        Action<Deck>? editDeck = null,
        DeckService? deckService = null)
    {
        _collectionService = collectionService;
        _deckService = deckService;
        _openDeck = openDeck;
        _addNote = addNote;
        _editDeck = editDeck;
        _goBack = goBack ?? (() => { });
        _programOptions = programOptions ?? new ProgramOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        Reload();
    }

    private DeckMainViewModel(Collection collection, Action<Deck> openDeck, Action goBack)
    {
        _deckService = null;
        _openDeck = openDeck;
        _goBack = goBack;
        _programOptions = new ProgramOptions();
        _timeProvider = TimeProvider.System;
        LoadDecks(collection);
    }

    public void Refresh() => Reload();

    public void Refresh(Collection collection) => LoadDecks(collection);

    private void Reload()
    {
        if (_collectionService is null)
        {
            return;
        }

        LoadDecks(_collectionService.LoadCollection());
    }

    private void LoadDecks(Collection collection)
    {
        DeckHierarchyNode tree = DeckHierarchy.BuildTree(collection.Decks);
        _roots = MapRows(tree.Children, depth: 0, collection.Id);
        RebuildVisibleRows();
    }

    private List<DeckTreeRowViewModel> MapRows(
        IEnumerable<DeckHierarchyNode> nodes,
        int depth,
        Guid collectionId)
    {
        var rows = new List<DeckTreeRowViewModel>();

        // Nodes are already sorted lexicographically at every level by DeckHierarchy.
        foreach (DeckHierarchyNode node in nodes)
        {
            var row = new DeckTreeRowViewModel(
                node.Name,
                node.Path,
                depth,
                node.Deck,
                node.HasChildren,
                node.CountDecksInSubtree(),
                isExpanded: !_collapsedPaths.Contains(node.Path),
                expansionChanged: OnRowExpansionChanged,
                openDeck: _openDeck,
                options: _programOptions,
                timeProvider: _timeProvider,
                addNote: _addNote,
                deleteDeck: DeleteDeck,
                editDeck: _editDeck,
                collectionId: collectionId);

            row.Children.AddRange(MapRows(node.Children, depth + 1, collectionId));
            rows.Add(row);
        }

        return rows;
    }

    private void OnRowExpansionChanged(DeckTreeRowViewModel row)
    {
        if (row.IsExpanded)
        {
            _collapsedPaths.Remove(row.FullPath);
        }
        else
        {
            _collapsedPaths.Add(row.FullPath);
        }

        RebuildVisibleRows();
    }

    /// <summary>Flattens the expanded tree into the single list the view binds to.</summary>
    private void RebuildVisibleRows()
    {
        var visible = new List<DeckTreeRowViewModel>();

        void Walk(DeckTreeRowViewModel row)
        {
            visible.Add(row);
            if (!row.IsExpanded)
            {
                return;
            }

            foreach (DeckTreeRowViewModel child in row.Children)
            {
                Walk(child);
            }
        }

        foreach (DeckTreeRowViewModel root in _roots)
        {
            Walk(root);
        }

        Decks = visible;
    }

    [ObservableProperty]
    public partial IReadOnlyList<DeckTreeRowViewModel> Decks { get; private set; } =
        Array.Empty<DeckTreeRowViewModel>();

    [ObservableProperty]
    public partial string NewDeckName { get; set; } = string.Empty;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void GoBack() => _goBack();

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void CreateDeck()
    {
        if (_collectionService is null || _deckService is null)
            return;

        string[] segments = DeckHierarchy.GetSegments(NewDeckName).ToArray();
        if (segments.Length == 0)
            return;

        string fullName = string.Join(DeckHierarchy.Separator, segments);
        bool alreadyExists = _collectionService.LoadCollection().Decks
            .Any(deck => string.Equals(
                string.Join(DeckHierarchy.Separator, DeckHierarchy.GetSegments(deck.Name)),
                fullName,
                StringComparison.OrdinalIgnoreCase));
        if (alreadyExists)
            return;

        _deckService.CreateDeck(fullName);
        NewDeckName = string.Empty;
        _collapsedPaths.Remove(fullName);
        Reload();
    }

    private void DeleteDeck(Deck deck)
    {
        if (_deckService is null)
            return;

        _deckService.DeleteDeck(deck.Id);
        _collapsedPaths.RemoveWhere(path =>
            path == deck.Name ||
            path.StartsWith(deck.Name + DeckHierarchy.Separator, StringComparison.Ordinal));
        Reload();
    }

    private static Collection CreateDesignTimeCollection()
    {
        var collection = new Collection();

        var languages = Deck.Create("Languages");
        AddDesignTimeNote(languages, "Hello", "Hallo");
        AddDesignTimeNote(languages, "Goodbye", "Auf Wiedersehen");
        collection.AddDeck(languages);

        var spanish = Deck.Create("Languages\x1fSpanish");
        AddDesignTimeNote(spanish, "Hola", "Hello");
        collection.AddDeck(spanish);

        var german = Deck.Create("Languages\x1fGerman");
        AddDesignTimeNote(german, "Hallo", "Hello");
        collection.AddDeck(german);

        var biology = Deck.Create("Biology");
        AddDesignTimeNote(biology, "Cell", "The basic unit of life");
        collection.AddDeck(biology);

        return collection;
    }

    private static void AddDesignTimeNote(Deck deck, string frontside, string backside)
    {
        Note note = Note.Create(frontside, backside);
        note.AddCard(note.GenerateCard(Guid.NewGuid(), Progress.Create(), DateTimeOffset.UtcNow));
        deck.AddNote(note);
    }
}
