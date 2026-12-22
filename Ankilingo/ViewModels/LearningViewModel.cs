using System;
using System.Linq;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using Ankilingo.Models.session;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class LearningViewModel : ViewModelBase
{
    private readonly SessionService? _sessionService;
    private readonly CollectionService? _collectionService;

    public event Action? DeckUnlocked;

    public LearningViewModel()
    {
        StatusText = "Create a learning session to start.";
    }

    public LearningViewModel(SessionService sessionService, CollectionService collectionService)
    {
        _sessionService = sessionService;
        _collectionService = collectionService;
        StatusText = "Create a learning session to start.";
    }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsUnlockPopupOpen { get; private set; }

    [ObservableProperty]
    public partial string UnlockedDeckName { get; private set; } = string.Empty;

    [RelayCommand]
    private void CreateSession()
    {
        if (_sessionService is null || _collectionService is null)
        {
            return;
        }

        var unlockedBefore = _collectionService.LoadCollection().Decks
            .Where(deck => deck.State == DeckState.UNLOCKED)
            .Select(deck => deck.Id)
            .ToHashSet();

        _sessionService.CreateLearningSession();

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
    }

    [RelayCommand]
    private void CloseUnlockPopup() => IsUnlockPopupOpen = false;
}
