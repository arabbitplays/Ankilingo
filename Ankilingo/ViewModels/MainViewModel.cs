using Ankilingo.Import;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using Ankilingo.Models.session;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly CollectionService? _collectionService;
    private readonly DeckMainViewModel _deckMainViewModel;
    private readonly ProgressService _progressService;
    private readonly AnkiImporter? _importer;
    private readonly SessionService? _sessionService;

    public MainViewModel()
    {
        _progressService = new ProgressService();
        _deckMainViewModel = new DeckMainViewModel();
        CurrentViewModel = _deckMainViewModel;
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
        SessionService? sessionService = null)
    {
        _collectionService = collectionService;
        _progressService = progressService;
        _importer = importer;
        _sessionService = sessionService;
        _deckMainViewModel = new DeckMainViewModel(collectionService, OpenDeck);
        CurrentViewModel = _deckMainViewModel;
        ImportDialogViewModel = new ImportViewModel();
    }

    [ObservableProperty]
    public partial ViewModelBase CurrentViewModel { get; private set; } = null!;

    [ObservableProperty]
    public partial ImportViewModel ImportDialogViewModel { get; private set; } = null!;

    [ObservableProperty]
    public partial bool IsImportPopupOpen { get; private set; }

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
            RefreshDecks,
            CloseImport);
        IsImportPopupOpen = true;
    }

    [RelayCommand]
    private void OpenLearning()
    {
        if (_collectionService is null || _sessionService is null)
        {
            return;
        }

        CurrentViewModel = new LearningViewModel(_sessionService, _collectionService);
    }

    private void CloseImport() => IsImportPopupOpen = false;

    private void RefreshDecks()
    {
        _deckMainViewModel.Refresh();
        CurrentViewModel = _deckMainViewModel;
    }

    private void OpenDeck(Deck deck)
    {
        CurrentViewModel = new DeckViewModel(deck, _progressService, ShowDecks);
    }

    [RelayCommand]
    private void ShowDecks()
    {
        CurrentViewModel = _deckMainViewModel;
    }
}
