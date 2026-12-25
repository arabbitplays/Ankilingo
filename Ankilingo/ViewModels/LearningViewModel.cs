using System;
using System.Linq;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using Ankilingo.Models.matching;
using Ankilingo.Models.session;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class LearningViewModel : ViewModelBase
{
    private readonly SessionService? _sessionService;
    private readonly MatchingService? _matchingService;
    private readonly CollectionService? _collectionService;
    private readonly Action<SessionRunner>? _startStandardGame;
    private readonly Action<MatchingRunner>? _startMatchingGame;

    public event Action? DeckUnlocked;

    public LearningViewModel()
    {
        StatusText = "Choose a mode to start.";
    }

    public LearningViewModel(
        SessionService sessionService,
        MatchingService matchingService,
        CollectionService collectionService,
        Action<SessionRunner> startStandardGame,
        Action<MatchingRunner> startMatchingGame)
    {
        _sessionService = sessionService;
        _matchingService = matchingService;
        _collectionService = collectionService;
        _startStandardGame = startStandardGame;
        _startMatchingGame = startMatchingGame;
        StatusText = "Choose a mode to start.";
    }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsUnlockPopupOpen { get; private set; }

    [ObservableProperty]
    public partial string UnlockedDeckName { get; private set; } = string.Empty;

    [RelayCommand]
    private void StartStandard() => StartStandardGame();

    [RelayCommand]
    private void StartMatching() => StartMatchingGame();

    private void StartStandardGame()
    {
        if (_sessionService is null || _collectionService is null)
        {
            return;
        }

        var unlockedBefore = _collectionService.LoadCollection().Decks
            .Where(deck => deck.State == DeckState.UNLOCKED)
            .Select(deck => deck.Id)
            .ToHashSet();

        SessionRunner runner = _sessionService.CreateSessionRunner();

        Deck? unlockedDeck = _collectionService.LoadCollection().Decks
            .FirstOrDefault(deck => deck.State == DeckState.UNLOCKED && !unlockedBefore.Contains(deck.Id));

        StatusText = "Session created.";
        if (unlockedDeck is not null)
        {
            UnlockedDeckName = unlockedDeck.Name;
            StatusText = $"New deck unlocked: {unlockedDeck.Name}. Session created.";
            IsUnlockPopupOpen = true;
            DeckUnlocked?.Invoke();
        }

        _startStandardGame?.Invoke(runner);
    }

    private void StartMatchingGame()
    {
        if (_matchingService is null)
        {
            return;
        }

        MatchingRunner? runner = _matchingService.CreateMatchingRunner();
        if (runner is null)
        {
            StatusText = "Not enough learned cards in unlocked decks to play matching.";
            return;
        }

        StatusText = "Matching game started.";
        _startMatchingGame?.Invoke(runner);
    }

    [RelayCommand]
    private void CloseUnlockPopup() => IsUnlockPopupOpen = false;
}
