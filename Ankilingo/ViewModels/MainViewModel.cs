using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models.accounts;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using Ankilingo.Models.events;
using Ankilingo.Models.hard;
using Ankilingo.Models.helper;
using Ankilingo.Models.matching;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Models.progression;
using Ankilingo.Models.quests;
using Ankilingo.Models.session;
using Ankilingo.Models.shop;
using Ankilingo.Services.Helper;
using Ankilingo.Util;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Avalonia;
using Avalonia.Styling;

namespace Ankilingo.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly CollectionService? _collectionService;
    private readonly DeckMainViewModel _deckMainViewModel;
    private readonly ProgressService _progressService;
    private readonly AnkiImporter? _importer;
    private readonly StandardModeService? _sessionService;
    private readonly DeckService? _deckService;
    private readonly MatchingService? _matchingService;
    private readonly HardModeService? _hardModeService;
    private readonly NoteService? _noteService;
    private readonly AccountService? _accountService;
    private readonly ShopFactory? _shopFactory;
    private readonly HelperService? _helperService;
    private readonly QuestService? _questService;
    private readonly EventMessageQueue? _eventQueue;
    private readonly SessionUpdater? _sessionUpdater;
    private readonly ProgramOptions _programOptions;
    private readonly TimeProvider _timeProvider;
    private readonly Stack<ViewModelBase> _backStack = new();
    private readonly Dictionary<ViewModelBase, Action> _sessionReleases = new();
    private LearningViewModel? _learningViewModel;
    private XpAwardResult? _pendingLevelUp;
    private XpAwardResult? _lastSessionXp;

    public MainViewModel()
    {
        _programOptions = new ProgramOptions();
        _timeProvider = TimeProvider.System;
        _progressService = new ProgressService();
        _deckMainViewModel = new DeckMainViewModel();
        CurrentViewModel = _deckMainViewModel;
        ImportDialogViewModel = new ImportViewModel();
        IsLoggedIn = true;
        Celebration.Dismissed += OnCelebrationDismissed;
        LevelUp.Dismissed += OnLevelUpDismissed;
    }

    public MainViewModel(CollectionService collectionService, ProgressService progressService)
        : this(collectionService, progressService, null, null)
    {
    }

    public MainViewModel(
        CollectionService collectionService,
        ProgressService progressService,
        AnkiImporter? importer,
        StandardModeService? sessionService = null,
        AccountService? accountService = null,
        MatchingService? matchingService = null,
        ProgramOptions? programOptions = null,
        TimeProvider? timeProvider = null,
        HelperService? helperService = null,
        ShopFactory? shopFactory = null,
        QuestService? questService = null,
        HardModeService? hardModeService = null,
        NoteService? noteService = null,
        EventMessageQueue? eventQueue = null,
        DeckService? deckService = null,
        SessionUpdater? sessionUpdater = null)
    {
        _collectionService = collectionService;
        _progressService = progressService;
        _programOptions = programOptions ?? new ProgramOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _importer = importer;
        _sessionService = sessionService;
        _matchingService = matchingService;
        _hardModeService = hardModeService;
        _noteService = noteService;
        _accountService = accountService;
        _shopFactory = shopFactory ?? (accountService is not null ? new ShopFactory(accountService) : null);
        _helperService = helperService;
        _questService = questService;
        _eventQueue = eventQueue;
        _deckService = deckService;
        _sessionUpdater = sessionUpdater;
        _eventQueue?.Subscribe(OnXpGained, typeof(XpGained));
        _sessionUpdater?.SessionsUpdated += OnSessionsUpdated;
        Celebration.Dismissed += OnCelebrationDismissed;
        LevelUp.Dismissed += OnLevelUpDismissed;
        _deckMainViewModel = new DeckMainViewModel(
            collectionService,
            OpenDeck,
            OpenLearning,
            _programOptions,
            _timeProvider,
            OpenCreateNote,
            OpenEditDeck,
            _deckService);
        CurrentViewModel = _deckMainViewModel;
        ImportDialogViewModel = new ImportViewModel();

        if (_accountService is not null)
        {
            AccountInfo? info = _accountService.GetAccountInfo();
            if (info is null)
            {
                CurrentViewModel = new RegisterViewModel(_accountService, LogIn);
                IsLoggedIn = false;
                _helperService?.Show(HelperIds.Registration);
                return;
            }

            _helperService?.Show(HelperIds.Greeting);
            LogIn(info);
        }
        else
        {
            IsLoggedIn = true;
            _helperService?.Show(HelperIds.Greeting);
        }
    }

    public CelebrationViewModel Celebration { get; } = new();
    public LevelUpViewModel LevelUp { get; } = new();

    public string Version => VersionManager.DisplayVersion;

    [ObservableProperty]
    public partial int CurrentLevel { get; private set; } = 1;

    [ObservableProperty]
    public partial ViewModelBase CurrentViewModel { get; private set; } = null!;

    [ObservableProperty]
    public partial ImportViewModel ImportDialogViewModel { get; private set; } = null!;

    [ObservableProperty]
    public partial bool IsImportPopupOpen { get; private set; }

    [ObservableProperty]
    public partial bool IsLoggedIn { get; private set; }

    [ObservableProperty]
    public partial string CurrentAccountName { get; private set; } = string.Empty;

    public string CurrentAccountInitial => string.IsNullOrWhiteSpace(CurrentAccountName)
        ? "?"
        : System.Globalization.StringInfo.GetNextTextElement(CurrentAccountName).ToUpperInvariant();

    public bool IsDarkMode => Application.Current?.RequestedThemeVariant != ThemeVariant.Light;

    public bool HandleEscape()
    {
        if (LevelUp.IsVisible)
        {
            LevelUp.Dismiss();
            return true;
        }

        if (Celebration.IsVisible)
        {
            Celebration.Dismiss();
            return true;
        }

        if (_learningViewModel?.IsUnlockPopupOpen == true)
        {
            _learningViewModel.CloseUnlockPopupCommand.Execute(null);
            return true;
        }

        return NavigateBack();
    }

    private void NavigateTo(ViewModelBase viewModel)
    {
        if (!ReferenceEquals(CurrentViewModel, viewModel))
        {
            _backStack.Push(CurrentViewModel);
            CurrentViewModel = viewModel;
        }
    }

    private void NavigateToRoot(ViewModelBase viewModel)
    {
        var leaving = new List<ViewModelBase>(_backStack) { CurrentViewModel };
        ReleaseSessions(leaving);
        _backStack.Clear();
        CurrentViewModel = viewModel;
    }

    private bool NavigateBack()
    {
        if (!_backStack.TryPop(out ViewModelBase? previous))
        {
            return false;
        }

        ViewModelBase leaving = CurrentViewModel;
        CurrentViewModel = previous;
        ReleaseSession(leaving);
        RefreshCurrentGameView();
        return true;
    }

    private void NavigateBackTo(ViewModelBase viewModel)
    {
        if (_backStack.TryPop(out ViewModelBase? popped) && !ReferenceEquals(popped, viewModel))
        {
            ReleaseSession(popped);
        }

        ViewModelBase leaving = CurrentViewModel;
        CurrentViewModel = viewModel;
        if (!ReferenceEquals(leaving, viewModel))
        {
            ReleaseSession(leaving);
        }

        RefreshCurrentGameView();
    }

    private void ReleaseSession(ViewModelBase view)
    {
        if (_sessionReleases.Remove(view, out Action? release))
        {
            release();
        }
    }

    private void ReleaseSessions(IEnumerable<ViewModelBase> views)
    {
        foreach (ViewModelBase view in views.Distinct())
        {
            ReleaseSession(view);
        }
    }

    private void OnSessionsUpdated()
    {
        var views = new List<ViewModelBase>();
        if (CurrentViewModel is not null)
            views.Add(CurrentViewModel);
        foreach (ViewModelBase view in _backStack)
        {
            if (!views.Contains(view))
                views.Add(view);
        }

        foreach (ViewModelBase view in views)
        {
            if (!ReferenceEquals(view, CurrentViewModel) && !_backStack.Contains(view))
                continue;

            bool isActive = ReferenceEquals(view, CurrentViewModel);
            RefreshGameView(view, isActive);
        }
    }

    private void RefreshCurrentGameView()
    {
        if (CurrentViewModel is not null)
            RefreshGameView(CurrentViewModel, isActive: true);
    }

    private static void RefreshGameView(ViewModelBase view, bool isActive)
    {
        switch (view)
        {
            case StandardGameViewModel standard:
                standard.RefreshCurrentCard(isActive);
                break;
            case HardModeGameViewModel hard:
                hard.RefreshCurrentCard(isActive);
                break;
            case MatchingGameViewModel matching:
                matching.Refresh(isActive);
                break;
        }
    }

    partial void OnIsLoggedInChanged(bool value)
    {
        OnPropertyChanged(nameof(CurrentAccountInitial));
    }

    partial void OnCurrentAccountNameChanged(string value) => OnPropertyChanged(nameof(CurrentAccountInitial));

    [RelayCommand]
    private void OpenImport()
    {
        if (_collectionService is null)
        {
            return;
        }

        ImportDialogViewModel = new ImportViewModel(
            _importer,
            _collectionService.LoadCollection(),
            OnImportCommitted,
            CloseImport);
        IsImportPopupOpen = false;
        NavigateTo(ImportDialogViewModel);
    }

    [RelayCommand]
    private void OpenExport()
    {
        if (_collectionService is null || _noteService is null)
        {
            return;
        }

        Collection collection = _collectionService.LoadCollection();
        NavigateTo(new ExportViewModel(collection, _noteService, () => NavigateBack(), OnExportCompleted));
    }

    private void OnExportCompleted(int noteCount)
    {
        NavigateBack();
        string message = noteCount == 1
            ? "Exported 1 note to CSV."
            : $"Exported {noteCount} notes to CSV.";
        ShowCelebration("Export complete!", message);
    }

    [RelayCommand]
    private void OpenLearning()
    {
        if (_collectionService is null)
        {
            return;
        }

        if (_sessionService is null || _matchingService is null)
        {
            NavigateToRoot(_deckMainViewModel);
            return;
        }

        _learningViewModel ??= new LearningViewModel(
            _sessionService,
            _matchingService,
            _collectionService,
            StartStandardGame,
            StartMatchingGame,
            _accountService,
            (title, message) => ShowCelebration(title, message),
            _hardModeService,
            StartHardModeGame);

        _learningViewModel.RefreshSessionState();
        NavigateToRoot(_learningViewModel);
    }

    [RelayCommand]
    private void ToggleDarkMode()
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        app.RequestedThemeVariant = IsDarkMode ? ThemeVariant.Light : ThemeVariant.Dark;
        OnPropertyChanged(nameof(IsDarkMode));
    }

    private void StartStandardGame(StandardModeRunner runner)
    {
        StandardGameViewModel game = null!;
        game = new StandardGameViewModel(runner, () =>
        {
            bool completed = runner.IsFinished();
            int rewardCoins = completed ? runner.RewardCoinsGranted : 0;
            bool streakCelebrationShown = TryCheckStreak(runner, rewardCoins);
            if (completed)
            {
                _helperService?.Show(HelperIds.SessionComplete);
            }
            OpenLearning();

            if (completed && !streakCelebrationShown)
            {
                string message = "You finished all cards in this session. Great work!";
                XpAwardResult? xp = ConsumeSessionXp();

                ShowCelebration(
                    "Learning session complete!",
                    message,
                    rewardCoins,
                    xp);
            }

            ScheduleLevelUpAfterCelebration();
        }, _programOptions, _helperService,
        card => EditStandardCard(card, game),
        card => DeleteStandardCard(card));

        game.CardsAnswered += () => TryCheckStreak(runner);
        NavigateTo(game);
    }

    private bool TryCheckStreak(StandardModeRunner runner, int sessionRewardCoins = 0)
    {
        if (_accountService is null)
        {
            return false;
        }

        if (runner.CardsAnswered < StandardModeRunner.DailyGoalCardCount && !runner.IsFinished())
        {
            return false;
        }

        if (!_accountService.CheckOffStreakForToday())
        {
            return false;
        }

        _helperService?.Show(HelperIds.StreakComplete);
        string message = "You reached your daily goal. Your streak is safe!";
        XpAwardResult? xp = sessionRewardCoins > 0 ? ConsumeSessionXp() : null;

        ShowStreakCelebration(
            "Streak checked!",
            message,
            sessionRewardCoins,
            xp);
        return true;
    }

    private void StartMatchingGame(MatchingRunner runner)
    {
        MatchingGameViewModel game = null!;
        game = new MatchingGameViewModel(runner, () =>
        {
            ReleaseSession(game);
            bool completed = runner.IsFinished() && runner.MatchedCount >= runner.TotalPairs;
            if (completed)
            {
                _helperService?.Show(HelperIds.SessionComplete);
            }
            OpenLearning();

            if (completed || runner.RewardCoinsGranted > 0)
            {
                string summary = completed
                    ? $"You matched all {runner.TotalPairs} pairs. Awesome!"
                    : $"You matched {runner.MatchedCount} pairs before time ran out.";
                XpAwardResult? xp = ConsumeSessionXp();

                ShowCelebration(
                    completed ? "All pairs matched!" : "Matching session finished",
                    summary,
                    runner.RewardCoinsGranted,
                    xp);
            }

            ScheduleLevelUpAfterCelebration();
        }, () =>
        {
            ReleaseSession(game);
            OpenLearning();
        }, _programOptions);
        _sessionReleases[game] = () => _matchingService?.ReleaseRunner(runner);
        NavigateTo(game);
    }

    private void StartHardModeGame(HardModeRunner runner)
    {
        HardModeGameViewModel game = null!;
        game = new HardModeGameViewModel(runner, () =>
        {
            ReleaseSession(game);
            bool completed = runner.IsFinished();
            if (completed)
            {
                _helperService?.Show(HelperIds.SessionComplete);
            }
            OpenLearning();

            if (completed)
            {
                string falseAnswers = runner.FalseAnswers == 1
                    ? "1 false answer"
                    : $"{runner.FalseAnswers} false answers";
                string message = runner.FalseAnswers == 0
                    ? $"You completed all {runner.CompletedCards} hard cards without a single false answer. Perfect!"
                    : $"You completed all {runner.CompletedCards} hard cards with {falseAnswers}.";
                XpAwardResult? xp = ConsumeSessionXp();

                ShowCelebration(
                    "Hard mode complete!",
                    message,
                    runner.RewardCoinsGranted,
                    xp);
            }

            ScheduleLevelUpAfterCelebration();
        },
        card => EditHardModeCard(card, game),
        card => DeleteHardModeCard(card),
        _helperService);
        _sessionReleases[game] = () => _hardModeService?.ReleaseRunner(runner);
        NavigateTo(game);
    }

    private void EditStandardCard(Card card, StandardGameViewModel game)
    {
        ShowNoteEditor(card, game);
    }

    private void DeleteStandardCard(Card card)
    {
        _noteService?.DeleteNote(card.NoteId);
    }

    private void EditHardModeCard(Card card, HardModeGameViewModel game)
    {
        ShowNoteEditor(card, game);
    }

    private void DeleteHardModeCard(Card card)
    {
        _noteService?.DeleteNote(card.NoteId);
    }

    private void ShowNoteEditor(
        Card card,
        ViewModelBase returnView,
        Action<Note>? onSaved = null,
        Func<ViewModelBase>? getReturnAfterSave = null)
    {
        if (_noteService is null)
            return;

        Note? note = _noteService.GetNote(card.NoteId);
        NavigateTo(new NoteEditViewModel(
            card,
            note,
            _noteService,
            savedNote => onSaved?.Invoke(savedNote),
            () => NavigateBackTo(getReturnAfterSave?.Invoke() ?? returnView),
            deck: null));
    }

    private void ShowCelebration(
        string title,
        string message,
        int coinReward = 0,
        XpAwardResult? xpReward = null)
    {
        Celebration.Show(
            title,
            message,
            useFlameAnimation: false,
            coinReward: coinReward,
            xpReward: xpReward?.DisplayBaseXp ?? 0,
            isDoubleXp: xpReward?.IsDoubleXp ?? false);
    }

    private void ShowStreakCelebration(
        string title,
        string message,
        int coinReward = 0,
        XpAwardResult? xpReward = null)
    {
        Celebration.Show(
            title,
            message,
            useFlameAnimation: true,
            coinReward: coinReward,
            xpReward: xpReward?.DisplayBaseXp ?? 0,
            isDoubleXp: xpReward?.IsDoubleXp ?? false);
    }

    private void OnXpGained(EventMessage message)
    {
        if (message is not XpGained gained)
        {
            return;
        }

        var result = new XpAwardResult(
            gained.Coins,
            gained.XpAmount,
            gained.PreviousXp,
            gained.NewXp,
            gained.BaseXp,
            gained.IsDoubleXp,
            gained.DoubleXpHoursAdded);
        _lastSessionXp = result;
        CurrentLevel = result.NewLevel;
        if (result.LevelsGained > 0)
        {
            _pendingLevelUp = _pendingLevelUp is null
                ? result
                : new XpAwardResult(
                    _pendingLevelUp.Coins + result.Coins,
                    _pendingLevelUp.XpGained + result.XpGained,
                    _pendingLevelUp.PreviousXp,
                    result.NewXp,
                    _pendingLevelUp.DisplayBaseXp + result.DisplayBaseXp,
                    _pendingLevelUp.IsDoubleXp || result.IsDoubleXp,
                    _pendingLevelUp.DoubleXpHoursAdded + result.DoubleXpHoursAdded);
        }
    }

    private XpAwardResult? ConsumeSessionXp()
    {
        if (_lastSessionXp is not { } xp)
        {
            return null;
        }

        _lastSessionXp = null;
        return xp.XpGained > 0 ? xp : null;
    }

    private void OnCelebrationDismissed()
    {
        if (_pendingLevelUp is not null)
        {
            PresentLevelUp();
        }
    }

    private void ScheduleLevelUpAfterCelebration()
    {
        if (_pendingLevelUp is null)
        {
            return;
        }

        if (!Celebration.IsVisible)
        {
            PresentLevelUp();
        }
    }

    private void PresentLevelUp()
    {
        if (_pendingLevelUp is not { } reward)
        {
            return;
        }

        _pendingLevelUp = null;
        CurrentLevel = reward.NewLevel;
        LevelUp.Show(reward);
    }

    private void OnLevelUpDismissed()
    {
        RefreshLevel();
        _helperService?.Show(HelperIds.LevelUp);
    }

    private void RefreshLevel()
    {
        if (_accountService?.GetAccount() is { } account)
        {
            CurrentLevel = LevelProgression.GetLevel(account.Xp);
        }
    }

    [RelayCommand]
    private void ShowAccount()
    {
        if (_accountService is null || !IsLoggedIn)
        {
            return;
        }

        AccountInfo? info = _accountService.GetAccountInfo();
        if (info is null)
        {
            NavigateToRoot(new RegisterViewModel(_accountService, LogIn));
            IsLoggedIn = false;
            _helperService?.Show(HelperIds.Registration);
            return;
        }

        NavigateTo(new AccountViewModel(
            _accountService,
            info,
            OpenLearning,
            OpenShop,
            _questService,
            _helperService));
    }

    private void OpenShop()
    {
        if (_accountService is null || _shopFactory is null || !IsLoggedIn)
        {
            return;
        }

        Account? account = _accountService.GetAccount();
        if (account is null)
        {
            return;
        }

        NavigateTo(new ShopViewModel(
            _shopFactory.CreateShop(account),
            _accountService,
            _helperService,
            ReturnFromShop));
    }

    private void ReturnFromShop()
    {
        NavigateBack();
        if (CurrentViewModel is AccountViewModel accountViewModel)
        {
            accountViewModel.Refresh();
        }
    }

    private void LogIn(AccountInfo info)
    {
        CurrentAccountName = info.Name;
        CurrentLevel = LevelProgression.GetLevel(info.Xp);
        IsLoggedIn = true;
        Account? account = _accountService?.GetAccount();
        if (account is not null)
        {
            _helperService?.SetSpriteSet(account.SelectedHelperSkin);
        }

        _questService?.GetOrCreateCurrentInstances();
        OpenLearning();
    }

    private void CloseImport()
    {
        IsImportPopupOpen = false;
        NavigateBack();
    }

    private void OnImportCommitted()
    {
        Collection? refreshedCollection = _collectionService?.LoadCollection();
        if (refreshedCollection is not null)
        {
            _deckMainViewModel.Refresh(refreshedCollection);
        }
        OpenLearning();
        ShowCelebration(
            "Import complete!",
            "Your imported cards are ready to learn.");
    }

    private void OpenDeck(Deck deck)
    {
        NavigateTo(CreateDeckViewModel(deck));
    }

    private void OpenEditDeck(Deck deck)
    {
        if (_collectionService is null || _deckService is null)
            return;

        var editor = new DeckEditViewModel(
            deck,
            _collectionService,
            _deckService,
            onSaved: () => _deckMainViewModel.Refresh(),
            onBack: () =>
            {
                _deckMainViewModel.Refresh();
                NavigateBackTo(_deckMainViewModel);
            });
        NavigateTo(editor);
    }

    private void OpenCreateNote(Deck deck)
    {
        if (_noteService is null)
            return;

        var editor = new NoteEditViewModel(
            deck,
            _noteService,
            _ => _deckMainViewModel.Refresh(),
            () =>
            {
                _deckMainViewModel.Refresh();
                NavigateBackTo(_deckMainViewModel);
            });
        NavigateTo(editor);
    }

    private void OpenCreateNoteFromDeck(Guid deckId)
    {
        if (_noteService is null)
            return;

        Collection collection = _collectionService?.LoadCollection() ?? new Collection();
        Deck? deck = collection.Decks.FirstOrDefault(candidate => candidate.Id == deckId);
        if (deck is null)
            return;

        var editor = new NoteEditViewModel(
            deck,
            _noteService,
            _ => _deckMainViewModel.Refresh(),
            () =>
            {
                _deckMainViewModel.Refresh();
                NavigateBackTo(ReloadDeckViewModel(deckId));
            });
        NavigateTo(editor);
    }

    private DeckViewModel CreateDeckViewModel(Deck deck)
    {
        Guid deckId = deck.Id;
        return new DeckViewModel(
            deck,
            _progressService,
            OpenLearning,
            card => EditDeckCard(card, deckId),
            card => DeleteDeckCard(card, deckId),
            _ => OpenCreateNoteFromDeck(deckId));
    }

    private ViewModelBase ReloadDeckViewModel(Guid deckId)
    {
        Collection collection = _collectionService?.LoadCollection() ?? new Collection();
        _deckMainViewModel.Refresh(collection);
        Deck? deck = collection.Decks.FirstOrDefault(candidate => candidate.Id == deckId);
        return deck is not null ? CreateDeckViewModel(deck) : _deckMainViewModel;
    }

    private void EditDeckCard(Card card, Guid deckId)
    {
        ViewModelBase deckView = CurrentViewModel;
        ShowNoteEditor(
            card,
            deckView,
            getReturnAfterSave: () => ReloadDeckViewModel(deckId));
    }

    private void DeleteDeckCard(Card card, Guid deckId)
    {
        if (_noteService is null)
            return;

        _noteService.DeleteNote(card.NoteId);
        CurrentViewModel = ReloadDeckViewModel(deckId);
    }

    [RelayCommand]
    private void ShowDecks()
    {
        if (!IsLoggedIn)
        {
            return;
        }

        _deckMainViewModel.Refresh();
        NavigateTo(_deckMainViewModel);
    }
}
