using System;
using System.Collections.ObjectModel;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Helpers;
using Ankilingo.Models.Modes.Hard;
using Ankilingo.Models.Modes.Matching;
using Ankilingo.Models.Modes.Session;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Progression;
using Ankilingo.Models.Quests;
using Ankilingo.Models.Scheduling;
using Ankilingo.Models.Shopping;
using Ankilingo.Util;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NLog;

namespace Ankilingo.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private readonly CollectionService? _collectionService;
    private readonly DeckMainViewModel _deckMainViewModel;
    private readonly ProgressService _progressService;
    private readonly AnkiImporter? _importer;
    private readonly CsvImporter? _csvImporter;
    private readonly StandardModeService? _sessionService;
    private readonly DeckService? _deckService;
    private readonly MatchingService? _matchingService;
    private readonly HardModeService? _hardModeService;
    private readonly NoteService? _noteService;
    private readonly AccountService? _accountService;
    private readonly ShopFactory? _shopFactory;
    private readonly HelperService? _helperService;
    private readonly QuestService? _questService;
    private readonly ProgramOptions _programOptions;
    private readonly TimeProvider _timeProvider;
    private readonly NavigationStack _navigation;
    private readonly RewardPresenter _rewards;
    private LearningViewModel? _learningViewModel;
    private bool _syncingCollections;

    public MainViewModel()
    {
        _programOptions = new ProgramOptions();
        _timeProvider = TimeProvider.System;
        _progressService = new ProgressService();
        _deckMainViewModel = new DeckMainViewModel();
        _navigation = new NavigationStack(_deckMainViewModel);
        _rewards = new RewardPresenter(eventQueue: null);
        ObserveNavigationAndRewards();
        ImportDialogViewModel = new ImportViewModel();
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
        SessionUpdater? sessionUpdater = null,
        CsvImporter? csvImporter = null)
    {
        _collectionService = collectionService;
        _progressService = progressService;
        _programOptions = programOptions ?? new ProgramOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _importer = importer;
        _csvImporter = csvImporter;
        _sessionService = sessionService;
        _matchingService = matchingService;
        _hardModeService = hardModeService;
        _noteService = noteService;
        _accountService = accountService;
        _shopFactory = shopFactory ?? (accountService is not null ? new ShopFactory(accountService) : null);
        _helperService = helperService;
        _questService = questService;
        _deckService = deckService;
        _rewards = new RewardPresenter(eventQueue);
        sessionUpdater?.SessionsUpdated += OnSessionsUpdated;
        _deckMainViewModel = new DeckMainViewModel(
            collectionService,
            OpenDeck,
            OpenLearning,
            _programOptions,
            _timeProvider,
            OpenCreateNote,
            OpenEditDeck,
            _deckService);
        _navigation = new NavigationStack(_deckMainViewModel);
        ObserveNavigationAndRewards();
        ImportDialogViewModel = new ImportViewModel();
        collectionService.CurrentCollectionChanged += OnCurrentCollectionChanged;
        RefreshCollections();

        _helperService?.Show(HelperIds.Greeting);
        if (_accountService?.GetAccountInfo() is { } info)
        {
            LogIn(info);
        }
    }

    public CelebrationViewModel Celebration => _rewards.Celebration;
    public LevelUpViewModel LevelUp => _rewards.LevelUp;

    public string Version => VersionManager.DisplayVersion;

    [ObservableProperty]
    public partial int CurrentLevel { get; private set; } = 1;

    public ViewModelBase CurrentViewModel => _navigation.Current;

    [ObservableProperty]
    public partial ImportViewModel ImportDialogViewModel { get; private set; } = null!;

    [ObservableProperty]
    public partial bool IsImportPopupOpen { get; private set; }

    [ObservableProperty]
    public partial string CurrentAccountName { get; private set; } = string.Empty;

    public string CurrentAccountInitial => string.IsNullOrWhiteSpace(CurrentAccountName)
        ? "?"
        : System.Globalization.StringInfo.GetNextTextElement(CurrentAccountName).ToUpperInvariant();

    /// <summary>The collections the header's picker offers.</summary>
    public ObservableCollection<CollectionOption> Collections { get; } = [];

    /// <summary>The collection decks, imports and study sessions work on. Setting it switches collection.</summary>
    [ObservableProperty]
    public partial CollectionOption? SelectedCollection { get; set; }

    public bool IsDarkMode => Application.Current?.RequestedThemeVariant != ThemeVariant.Light;

    /// <summary>The sidebar section the current page belongs to.</summary>
    public AppSection CurrentSection => CurrentViewModel switch
    {
        DeckMainViewModel or DeckViewModel or DeckEditViewModel or NoteEditViewModel => AppSection.Decks,
        CollectionsViewModel => AppSection.Collections,
        ImportViewModel => AppSection.Import,
        ExportViewModel => AppSection.Export,
        AccountViewModel or ShopViewModel => AppSection.Account,
        _ => AppSection.Learn
    };

    public bool IsLearnSection => CurrentSection == AppSection.Learn;
    public bool IsDecksSection => CurrentSection == AppSection.Decks;
    public bool IsCollectionsSection => CurrentSection == AppSection.Collections;
    public bool IsImportSection => CurrentSection == AppSection.Import;
    public bool IsExportSection => CurrentSection == AppSection.Export;
    public bool IsAccountSection => CurrentSection == AppSection.Account;

    public bool HandleEscape()
    {
        if (_rewards.DismissOverlay())
            return true;

        if (_learningViewModel?.IsUnlockPopupOpen == true)
        {
            _learningViewModel.CloseUnlockPopupCommand.Execute(null);
            return true;
        }

        return _navigation.Back();
    }

    private void ObserveNavigationAndRewards()
    {
        _navigation.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(NavigationStack.Current))
                return;

            OnPropertyChanged(nameof(CurrentViewModel));
            OnPropertyChanged(nameof(CurrentSection));
            OnPropertyChanged(nameof(IsLearnSection));
            OnPropertyChanged(nameof(IsDecksSection));
            OnPropertyChanged(nameof(IsCollectionsSection));
            OnPropertyChanged(nameof(IsImportSection));
            OnPropertyChanged(nameof(IsExportSection));
            OnPropertyChanged(nameof(IsAccountSection));
        };
        _navigation.ReturnedTo += view => RefreshGameView(view, isActive: true);
        _rewards.LevelChanged += level => CurrentLevel = level;
        _rewards.LevelUpDismissed += OnLevelUpDismissed;
    }

    private void OnSessionsUpdated()
    {
        RefreshGameView(CurrentViewModel, isActive: true);
        foreach (ViewModelBase view in _navigation.BackStack)
        {
            if (!ReferenceEquals(view, CurrentViewModel))
                RefreshGameView(view, isActive: false);
        }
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

    partial void OnCurrentAccountNameChanged(string value) => OnPropertyChanged(nameof(CurrentAccountInitial));

    partial void OnSelectedCollectionChanged(CollectionOption? value)
    {
        if (_syncingCollections || value is null || _collectionService is null)
            return;

        _collectionService.SetCurrentCollection(value.Id);
    }

    /// <summary>
    ///     Reloads the picker's collections and selects the current one. The list is only rebuilt
    ///     when collections were added, renamed or removed: rebuilding it while the picker is
    ///     applying the user's choice would leave the picker without a selection, showing no text.
    /// </summary>
    private void RefreshCollections()
    {
        if (_collectionService is null)
            return;

        _syncingCollections = true;
        try
        {
            Guid currentId = _collectionService.CurrentCollectionId;
            CollectionOption[] options = _collectionService.GetCollections()
                .Select(collection => new CollectionOption(collection.Id, collection.Name))
                .ToArray();
            if (!Collections.SequenceEqual(options))
            {
                Collections.Clear();
                foreach (CollectionOption option in options)
                    Collections.Add(option);
            }

            SelectedCollection = Collections.FirstOrDefault(option => option.Id == currentId);
        }
        finally
        {
            _syncingCollections = false;
        }
    }

    /// <summary>
    ///     Drops every view that shows the previous collection, such as decks, an import or a
    ///     running game, and returns to learning. The collection manager stays open if it was.
    /// </summary>
    private void OnCurrentCollectionChanged(Guid collectionId)
    {
        ViewModelBase previous = CurrentViewModel;
        _learningViewModel = null;
        RefreshCollections();
        _deckMainViewModel.Refresh();
        OpenLearning();

        if (previous is CollectionsViewModel collections)
        {
            collections.Reload();
            _navigation.Push(collections);
        }
    }

    [RelayCommand]
    private void ManageCollections()
    {
        if (_collectionService is null)
            return;

        if (CurrentViewModel is CollectionsViewModel)
            return;

        _navigation.Push(new CollectionsViewModel(
            _collectionService,
            onCollectionsChanged: RefreshCollections,
            onBack: () => _navigation.Back()));
    }

    [RelayCommand]
    private void OpenImport()
    {
        if (_collectionService is null)
        {
            return;
        }

        ImportDialogViewModel = new ImportViewModel(
            _importer,
            _csvImporter,
            _collectionService.LoadCollection(),
            OnImportCommitted,
            CloseImport);
        IsImportPopupOpen = false;
        _navigation.Push(ImportDialogViewModel);
    }

    [RelayCommand]
    private void OpenExport()
    {
        if (_collectionService is null || _noteService is null)
        {
            return;
        }

        Collection collection = _collectionService.LoadCollection();
        _navigation.Push(new ExportViewModel(collection, _noteService, () => _navigation.Back(), OnExportCompleted));
    }

    private void OnExportCompleted(int noteCount)
    {
        _navigation.Back();
        string message = noteCount == 1
            ? "Exported 1 note to CSV."
            : $"Exported {noteCount} notes to CSV.";
        _rewards.ShowCelebration("Export complete!", message);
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
            _navigation.ResetTo(_deckMainViewModel);
            return;
        }

        _learningViewModel ??= new LearningViewModel(
            _sessionService,
            _matchingService,
            _collectionService,
            StartStandardGame,
            StartMatchingGame,
            _accountService,
            _rewards.ShowCelebration,
            _hardModeService,
            StartHardModeGame);

        _learningViewModel.RefreshSessionState();
        _navigation.ResetTo(_learningViewModel);
    }

    [RelayCommand]
    private void ToggleDarkMode()
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        ThemeVariant theme = IsDarkMode ? ThemeVariant.Light : ThemeVariant.Dark;
        app.RequestedThemeVariant = theme;
        ThemePreference.Save(theme);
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
            EndSession(
                completed,
                completed && !streakCelebrationShown ? "Learning session complete!" : null,
                "You finished all cards in this session. Great work!",
                rewardCoins);
        }, _programOptions, _helperService,
        card => ShowNoteEditor(card, game),
        DeleteNote);

        game.CardsAnswered += () => TryCheckStreak(runner);
        _navigation.Push(game);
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
        _rewards.ShowStreakCelebration(
            "Streak checked!",
            "You reached your daily goal. Your streak is safe!",
            sessionRewardCoins);
        return true;
    }

    private void StartMatchingGame(MatchingRunner runner)
    {
        MatchingGameViewModel game = null!;
        game = new MatchingGameViewModel(runner, () =>
        {
            _navigation.Release(game);
            bool completed = runner.IsFinished() && runner.MatchedCount >= runner.TotalPairs;
            EndSession(
                completed,
                completed || runner.RewardCoinsGranted > 0
                    ? completed ? "All pairs matched!" : "Matching session finished"
                    : null,
                completed
                    ? $"You matched all {runner.TotalPairs} pairs. Awesome!"
                    : $"You matched {runner.MatchedCount} pairs before time ran out.",
                runner.RewardCoinsGranted);
        }, () =>
        {
            _navigation.Release(game);
            OpenLearning();
        }, _programOptions);
        _navigation.ReleaseWhenClosed(game, () => _matchingService?.ReleaseRunner(runner));
        _navigation.Push(game);
    }

    private void StartHardModeGame(HardModeRunner runner)
    {
        HardModeGameViewModel game = null!;
        game = new HardModeGameViewModel(runner, () =>
        {
            _navigation.Release(game);
            bool completed = runner.IsFinished();
            string falseAnswers = runner.FalseAnswers == 1
                ? "1 false answer"
                : $"{runner.FalseAnswers} false answers";
            EndSession(
                completed,
                completed ? "Hard mode complete!" : null,
                runner.FalseAnswers == 0
                    ? $"You completed all {runner.CompletedCards} hard cards without a single false answer. Perfect!"
                    : $"You completed all {runner.CompletedCards} hard cards with {falseAnswers}.",
                runner.RewardCoinsGranted);
        },
        card => ShowNoteEditor(card, game),
        DeleteNote,
        _helperService);
        _navigation.ReleaseWhenClosed(game, () => _hardModeService?.ReleaseRunner(runner));
        _navigation.Push(game);
    }

    /// <summary>
    ///     Returns from a finished or abandoned session to the learning view, celebrating with
    ///     <paramref name="celebrationTitle" /> unless it is null, then shows any level-up.
    /// </summary>
    private void EndSession(bool completed, string? celebrationTitle, string celebrationMessage, int rewardCoins)
    {
        if (completed)
        {
            _helperService?.Show(HelperIds.SessionComplete);
        }
        OpenLearning();

        if (celebrationTitle is not null)
        {
            _rewards.ShowSessionCelebration(celebrationTitle, celebrationMessage, rewardCoins);
        }

        _rewards.PresentLevelUpUnlessCelebrating();
    }

    private void DeleteNote(Card card)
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

        if (_noteService.GetNote(card.NoteId) is not { } note)
        {
            Logger.Warn("Note editor not opened: note {0} of card {1} no longer exists.", card.NoteId, card.Id);
            return;
        }

        _navigation.Push(new NoteEditViewModel(
            card,
            note,
            _noteService,
            savedNote => onSaved?.Invoke(savedNote),
            () => _navigation.BackTo(getReturnAfterSave?.Invoke() ?? returnView),
            deck: null));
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
        if (_accountService?.GetAccountInfo() is not { } info)
        {
            return;
        }

        _navigation.Push(new AccountViewModel(
            _accountService,
            info,
            OpenLearning,
            OpenShop,
            _questService,
            _helperService));
    }

    private void OpenShop()
    {
        if (_accountService is null || _shopFactory is null)
        {
            return;
        }

        Account? account = _accountService.GetAccount();
        if (account is null)
        {
            return;
        }

        _navigation.Push(new ShopViewModel(
            _shopFactory.CreateShop(account),
            _accountService,
            _helperService,
            ReturnFromShop));
    }

    private void ReturnFromShop()
    {
        _navigation.Back();
        if (CurrentViewModel is AccountViewModel accountViewModel)
        {
            accountViewModel.Refresh();
        }
    }

    private void LogIn(AccountInfo info)
    {
        CurrentAccountName = info.Name;
        CurrentLevel = LevelProgression.GetLevel(info.Xp);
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
        _navigation.Back();
    }

    private void OnImportCommitted()
    {
        Collection? refreshedCollection = _collectionService?.LoadCollection();
        if (refreshedCollection is not null)
        {
            _deckMainViewModel.Refresh(refreshedCollection);
        }
        OpenLearning();
        _rewards.ShowCelebration(
            "Import complete!",
            "Your imported cards are ready to learn.");
    }

    private void OpenDeck(Deck deck)
    {
        _navigation.Push(CreateDeckViewModel(deck));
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
                _navigation.BackTo(_deckMainViewModel);
            });
        _navigation.Push(editor);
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
                _navigation.BackTo(_deckMainViewModel);
            });
        _navigation.Push(editor);
    }

    private void OpenCreateNoteFromDeck(Guid deckId)
    {
        if (_noteService is null)
            return;

        // The editor only needs the deck's identity, not its cards.
        Deck? deck = _collectionService?.GetDecks().FirstOrDefault(candidate => candidate.Id == deckId);
        if (deck is null)
            return;

        var editor = new NoteEditViewModel(
            deck,
            _noteService,
            _ => _deckMainViewModel.Refresh(),
            () =>
            {
                _deckMainViewModel.Refresh();
                _navigation.BackTo(ReloadDeckViewModel(deckId));
            });
        _navigation.Push(editor);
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
        _navigation.Replace(ReloadDeckViewModel(deckId));
    }

    [RelayCommand]
    private void ShowDecks()
    {
        _deckMainViewModel.Refresh();
        _navigation.Push(_deckMainViewModel);
    }
}

/// <summary>The sidebar sections of the main window.</summary>
public enum AppSection
{
    Learn,
    Decks,
    Collections,
    Import,
    Export,
    Account
}
