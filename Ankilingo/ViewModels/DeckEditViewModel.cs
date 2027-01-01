using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class DeckEditViewModel : ViewModelBase
{
    public const string RootLabel = "Root (top level)";

    private readonly CollectionService? _collectionService;
    private readonly DeckService? _deckService;
    private readonly Deck? _deck;
    private readonly Action? _onSaved;
    private readonly Action? _onBack;
    private string _savedFullPath = string.Empty;

    public DeckEditViewModel()
    {
        Name = "Sample Deck";
        AvailableParents = Array.Empty<ParentDeckOption>();
        _savedFullPath = Name;
    }

    public DeckEditViewModel(
        Deck deck,
        CollectionService collectionService,
        DeckService deckService,
        Action? onSaved = null,
        Action? onBack = null)
    {
        _deck = deck ?? throw new ArgumentNullException(nameof(deck));
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _deckService = deckService ?? throw new ArgumentNullException(nameof(deckService));
        _onSaved = onSaved;
        _onBack = onBack;

        _savedFullPath = NormalizePath(deck.Name);
        Name = DeckHierarchy.GetShortName(deck.Name);
        AvailableParents = BuildParentOptions(collectionService, deck);
        string parentPath = GetParentPath(_savedFullPath);
        SelectedParent = AvailableParents.FirstOrDefault(option =>
                string.Equals(option.ParentPath ?? string.Empty, parentPath, StringComparison.OrdinalIgnoreCase))
            ?? AvailableParents.First(option => option.IsRoot);
    }

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    public IReadOnlyList<ParentDeckOption> AvailableParents { get; }

    [ObservableProperty]
    public partial ParentDeckOption? SelectedParent { get; set; }

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public bool HasUnsavedChanges => _deck is not null &&
        !string.Equals(BuildDesiredPath(), _savedFullPath, StringComparison.Ordinal);

    public string DeckPath => string.IsNullOrWhiteSpace(Name)
        ? DeckHierarchy.GetDisplayName(_savedFullPath)
        : DeckHierarchy.GetDisplayName(BuildDesiredPath());

    partial void OnNameChanged(string value)
    {
        ErrorMessage = string.Empty;
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(DeckPath));
    }

    partial void OnSelectedParentChanged(ParentDeckOption? value)
    {
        ErrorMessage = string.Empty;
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(DeckPath));
    }

    partial void OnErrorMessageChanged(string value) => OnPropertyChanged(nameof(HasError));

    /// <summary>Persists changes. Returns false and sets <see cref="ErrorMessage"/> on failure.</summary>
    public bool TrySave()
    {
        if (_deck is null || _deckService is null || !HasUnsavedChanges)
            return true;

        string shortName = Name.Trim();
        if (shortName.Length == 0)
        {
            ErrorMessage = "Deck name cannot be empty.";
            return false;
        }

        if (shortName.Contains(DeckHierarchy.Separator) ||
            shortName.Contains("::", StringComparison.Ordinal))
        {
            ErrorMessage = "Deck name cannot contain '::'.";
            return false;
        }

        string targetPath = BuildDesiredPath(shortName);
        if (!_deckService.TryRenameDeck(_deck.Id, targetPath, out string? error))
        {
            ErrorMessage = error ?? "Could not update the deck.";
            return false;
        }

        _savedFullPath = targetPath;
        if (!string.Equals(Name, shortName, StringComparison.Ordinal))
            Name = shortName;

        ErrorMessage = string.Empty;
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(DeckPath));
        _onSaved?.Invoke();
        return true;
    }

    [RelayCommand]
    private void Save()
    {
        if (TrySave())
            _onBack?.Invoke();
    }

    [RelayCommand]
    private void Back()
    {
        if (!HasUnsavedChanges || TrySave())
            _onBack?.Invoke();
    }

    private string BuildDesiredPath(string? shortName = null)
    {
        string trimmedName = (shortName ?? Name).Trim();
        string parentPath = SelectedParent?.ParentPath ?? string.Empty;
        if (trimmedName.Length == 0)
            return parentPath;
        return parentPath.Length == 0
            ? trimmedName
            : parentPath + DeckHierarchy.Separator + trimmedName;
    }

    private static IReadOnlyList<ParentDeckOption> BuildParentOptions(
        CollectionService collectionService,
        Deck deck)
    {
        string currentPath = NormalizePath(deck.Name);
        var options = new List<ParentDeckOption>
        {
            new((string?)null, RootLabel)
        };
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Deck candidate in collectionService.LoadCollection().Decks)
        {
            string candidatePath = NormalizePath(candidate.Name);
            if (string.Equals(candidatePath, currentPath, StringComparison.OrdinalIgnoreCase) ||
                candidatePath.StartsWith(currentPath + DeckHierarchy.Separator, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (seenPaths.Add(candidatePath))
            {
                options.Add(new ParentDeckOption(
                    candidate,
                    candidatePath,
                    DeckHierarchy.GetDisplayName(candidatePath)));
            }
        }

        // Prefix-only folders can exist without a real parent deck. Keep the current
        // parent selectable so editing a name does not silently move the deck to root.
        string parentPath = GetParentPath(currentPath);
        if (parentPath.Length > 0 && seenPaths.Add(parentPath))
        {
            options.Add(new ParentDeckOption(
                parentPath,
                DeckHierarchy.GetDisplayName(parentPath)));
        }

        return options
            .OrderBy(option => option.IsRoot ? 0 : 1)
            .ThenBy(option => option.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string GetParentPath(string normalizedPath)
    {
        string[] segments = normalizedPath.Split(DeckHierarchy.Separator);
        return segments.Length <= 1
            ? string.Empty
            : string.Join(DeckHierarchy.Separator, segments[..^1]);
    }

    private static string NormalizePath(string? name)
    {
        return string.Join(DeckHierarchy.Separator, DeckHierarchy.GetSegments(name));
    }
}
