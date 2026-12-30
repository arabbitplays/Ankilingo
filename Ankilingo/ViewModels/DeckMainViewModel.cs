using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.progress;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Ankilingo.ViewModels;

public partial class DeckMainViewModel : ViewModelBase
{
    private readonly CollectionService? _collectionService;
    private readonly Action<Deck> _openDeck;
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
        TimeProvider? timeProvider = null)
    {
        _collectionService = collectionService;
        _openDeck = openDeck;
        _goBack = goBack ?? (() => { });
        _programOptions = programOptions ?? new ProgramOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        Reload();
    }

    private DeckMainViewModel(Collection collection, Action<Deck> openDeck, Action goBack)
    {
        _openDeck = openDeck;
        _goBack = goBack;
        _programOptions = new ProgramOptions();
        _timeProvider = TimeProvider.System;
        LoadDecks(collection.Decks);
    }

    public void Refresh() => Reload();

    public void Refresh(Collection collection) => LoadDecks(collection.Decks);

    private void Reload()
    {
        if (_collectionService is null)
        {
            return;
        }

        LoadDecks(_collectionService.LoadCollection().Decks);
    }

    private void LoadDecks(IReadOnlyList<Deck> decks)
    {
        DeckHierarchyNode tree = DeckHierarchy.BuildTree(decks);
        _roots = MapRows(tree.Children, depth: 0);
        RebuildVisibleRows();
    }

    private List<DeckTreeRowViewModel> MapRows(IEnumerable<DeckHierarchyNode> nodes, int depth)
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
                timeProvider: _timeProvider);

            row.Children.AddRange(MapRows(node.Children, depth + 1));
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

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void GoBack() => _goBack();

    private static Collection CreateDesignTimeCollection()
    {
        var collection = new Collection();

        var languages = Deck.Create("Languages");
        languages.AddCard(CreateCard("Hello", "Hallo"));
        languages.AddCard(CreateCard("Goodbye", "Auf Wiedersehen"));
        collection.AddDeck(languages);

        var spanish = Deck.Create("Languages\x1fSpanish");
        spanish.AddCard(CreateCard("Hola", "Hello"));
        collection.AddDeck(spanish);

        var german = Deck.Create("Languages\x1fGerman");
        german.AddCard(CreateCard("Hallo", "Hello"));
        collection.AddDeck(german);

        var biology = Deck.Create("Biology");
        biology.AddCard(CreateCard("Cell", "The basic unit of life"));
        collection.AddDeck(biology);

        return collection;
    }

    private static Card CreateCard(string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), DateTimeOffset.UtcNow, frontside, backside);
    }
}
