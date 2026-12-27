using System;
using System.Linq;
using Ankilingo.Models.accounts;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using Ankilingo.Models.matching;
using Ankilingo.Models.session;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class LearningViewModel : ViewModelBase
{
    public const string SessionFinishedMessage =
        "Geduld mi Sol, du hast dein Tagsziel schon erreicht. Probiere gerne einen der anderen Modi <3";

    private readonly SessionService? _sessionService;
    private readonly MatchingService? _matchingService;
    private readonly CollectionService? _collectionService;
    private readonly AccountService? _accountService;
    private readonly Action<SessionRunner>? _startStandardGame;
    private readonly Action<MatchingRunner>? _startMatchingGame;
    private readonly Action<string, string, string>? _showPopup;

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
        Action<MatchingRunner> startMatchingGame,
        AccountService? accountService = null,
        Action<string, string, string>? showPopup = null)
    {
        _sessionService = sessionService;
        _matchingService = matchingService;
        _collectionService = collectionService;
        _accountService = accountService;
        _startStandardGame = startStandardGame;
        _startMatchingGame = startMatchingGame;
        _showPopup = showPopup;
        StatusText = "Choose a mode to start.";
        RefreshSessionState();
    }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsUnlockPopupOpen { get; private set; }

    [ObservableProperty]
    public partial bool IsStandardSessionFinished { get; private set; }

    [ObservableProperty]
    public partial bool IsStreakCheckedToday { get; private set; }

    [ObservableProperty]
    public partial string UnlockedDeckName { get; private set; } = string.Empty;

    public void RefreshSessionState()
    {
        IsStandardSessionFinished = _sessionService?.IsCurrentSessionFinished() == true;
        IsStreakCheckedToday = _accountService?.IsStreakCheckedForToday() == true;
    }

    [RelayCommand]
    private void ShowSessionFinishedMessage()
    {
        if (!IsStandardSessionFinished)
        {
            return;
        }

        _showPopup?.Invoke(string.Empty, "Tagesziel erreicht", SessionFinishedMessage);
    }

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

        RefreshSessionState();
        if (IsStandardSessionFinished)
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

        if (unlockedDeck is not null)
        {
            UnlockedDeckName = unlockedDeck.Name;
            StatusText = $"New deck unlocked: {unlockedDeck.Name}.";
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
