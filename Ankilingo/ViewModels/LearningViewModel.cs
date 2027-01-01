using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Modes.Hard;
using Ankilingo.Models.Modes.Matching;
using Ankilingo.Models.Modes.Standard;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class LearningViewModel : ViewModelBase
{
    public const string SessionFinishedMessage =
        "Geduld mi Sol, du hast dein Tagsziel schon erreicht. Probiere gerne einen der anderen Modi <3";

    private readonly StandardModeService? _standardModeService;
    private readonly MatchingService? _matchingService;
    private readonly HardModeService? _hardModeService;
    private readonly CollectionService? _collectionService;
    private readonly AccountService? _accountService;
    private readonly Action<StandardModeRunner>? _startStandardGame;
    private readonly Action<MatchingRunner>? _startMatchingGame;
    private readonly Action<HardModeRunner>? _startHardModeGame;
    private readonly Action<string, string>? _showPopup;
    private readonly Queue<string> _pendingUnlockedDeckNames = new();
    private StandardModeRunner? _pendingSessionRunner;

    public event Action? DeckUnlocked;

    public LearningViewModel()
    {
    }

    public LearningViewModel(
        StandardModeService learningModeService,
        MatchingService matchingService,
        CollectionService collectionService,
        Action<StandardModeRunner> startStandardGame,
        Action<MatchingRunner> startMatchingGame,
        AccountService? accountService = null,
        Action<string, string>? showPopup = null,
        HardModeService? hardModeService = null,
        Action<HardModeRunner>? startHardModeGame = null)
    {
        _standardModeService = learningModeService;
        _matchingService = matchingService;
        _hardModeService = hardModeService;
        _collectionService = collectionService;
        _accountService = accountService;
        _startStandardGame = startStandardGame;
        _startMatchingGame = startMatchingGame;
        _startHardModeGame = startHardModeGame;
        _showPopup = showPopup;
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
        IsStandardSessionFinished = _standardModeService?.IsCurrentSessionFinished() == true;
        IsStreakCheckedToday = _accountService?.IsStreakCheckedForToday() == true;
    }

    [RelayCommand]
    private void ShowSessionFinishedMessage()
    {
        if (!IsStandardSessionFinished)
        {
            return;
        }

        _showPopup?.Invoke("Tagesziel erreicht", SessionFinishedMessage);
    }

    [RelayCommand]
    private void StartStandard() => StartStandardGame();

    [RelayCommand]
    private void StartMatching() => StartMatchingGame();

    [RelayCommand]
    private void StartHardMode() => StartHardModeGame();

    private void StartStandardGame()
    {
        if (_standardModeService is null || _collectionService is null)
        {
            return;
        }

        RefreshSessionState();
        if (IsStandardSessionFinished)
        {
            return;
        }

        var unlockedBefore = _collectionService.GetDecks()
            .Where(deck => deck.State == DeckState.UNLOCKED)
            .Select(deck => deck.Id)
            .ToHashSet();

        StandardModeRunner? runner = _standardModeService.CreateSessionRunner();
        if (runner is null)
        {
            StatusText = "No cards to study today. Add or import cards to start a session.";
            return;
        }

        StatusText = string.Empty;

        string[] unlockedDeckNames = _collectionService.GetDecks()
            .Where(deck => deck.State == DeckState.UNLOCKED && !unlockedBefore.Contains(deck.Id))
            .Select(deck => deck.Name)
            .ToArray();

        if (unlockedDeckNames.Length == 0)
        {
            _startStandardGame?.Invoke(runner);
            return;
        }

        _pendingSessionRunner = runner;
        foreach (string deckName in unlockedDeckNames)
        {
            _pendingUnlockedDeckNames.Enqueue(deckName);
        }

        ShowNextUnlockPopup();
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

        StatusText = string.Empty;
        _startMatchingGame?.Invoke(runner);
    }

    private void StartHardModeGame()
    {
        if (_hardModeService is null)
        {
            return;
        }

        HardModeRunner? runner = _hardModeService.CreateRunner();
        if (runner is null)
        {
            StatusText = "No cards in unlocked decks to play hard mode.";
            return;
        }

        StatusText = string.Empty;
        _startHardModeGame?.Invoke(runner);
    }

    [RelayCommand]
    private void CloseUnlockPopup()
    {
        IsUnlockPopupOpen = false;
        ShowNextUnlockPopup();
    }

    private void ShowNextUnlockPopup()
    {
        if (_pendingUnlockedDeckNames.TryDequeue(out string? deckName))
        {
            UnlockedDeckName = deckName;
            IsUnlockPopupOpen = true;
            DeckUnlocked?.Invoke();
            return;
        }

        StandardModeRunner? runner = _pendingSessionRunner;
        _pendingSessionRunner = null;
        if (runner is not null)
        {
            _startStandardGame?.Invoke(runner);
        }
    }
}
