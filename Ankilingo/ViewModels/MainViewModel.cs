using Ankilingo.Import;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly CollectionService _collectionService;
    private readonly DeckMainViewModel _deckMainViewModel;
    private readonly ProgressService _progressService;
    private readonly AnkiImporter _importer;

    public MainViewModel()
    {
        _collectionService = new CollectionService();
        _progressService = new ProgressService();
        _importer = new AnkiImporter(_progressService);
        _deckMainViewModel = new DeckMainViewModel();
        CurrentViewModel = _deckMainViewModel;
        ImportDialogViewModel = new ImportViewModel();
    }

    public MainViewModel(CollectionService collectionService, ProgressService progressService)
        : this(collectionService, progressService, new AnkiImporter(progressService))
    {
    }

    public MainViewModel(
        CollectionService collectionService,
        ProgressService progressService,
        AnkiImporter importer)
    {
        _collectionService = collectionService;
        _progressService = progressService;
        _importer = importer;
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
        ImportDialogViewModel = new ImportViewModel(
            _importer,
            _collectionService.LoadCollection(),
            RefreshDecks,
            CloseImport);
        IsImportPopupOpen = true;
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

    private void ShowDecks()
    {
        CurrentViewModel = _deckMainViewModel;
    }
}
