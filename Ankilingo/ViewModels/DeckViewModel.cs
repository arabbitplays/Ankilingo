using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class DeckViewModel : ViewModelBase
{
    private readonly Deck _deck;
    private readonly Action _goBack;
    private readonly Action<Deck>? _addNote;

    public DeckViewModel() : this(CreateDesignTimeDeck(), new ProgressService(), () => { })
    {
    }

    public DeckViewModel(
        Deck deck,
        ProgressService progressService,
        Action goBack,
        Action<Card>? editNote = null,
        Action<Card>? deleteNote = null,
        Action<Deck>? addNote = null)
    {
        _deck = deck;
        _goBack = goBack;
        _addNote = addNote;

        // Show only the leaf name; the full parent path is implicit in the deck tree.
        DeckName = DeckHierarchy.GetShortName(deck.Name);
        CardCountText = deck.GetCardCount() == 1
            ? "1 card"
            : $"{deck.GetCardCount()} cards";
        Cards = deck.Cards
            .Select(card => new CardListItemViewModel(card, progressService, editNote, deleteNote))
            .ToArray();
    }

    [ObservableProperty]
    public partial string DeckName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CardCountText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<CardListItemViewModel> Cards { get; private set; } =
        Array.Empty<CardListItemViewModel>();

    [RelayCommand]
    private void GoBack() => _goBack();

    [RelayCommand]
    private void AddNote() => _addNote?.Invoke(_deck);

    private static Deck CreateDesignTimeDeck()
    {
        var deck = Deck.Create("Sample Deck");
        AddDesignTimeNote(deck, Progress.Create(), "What is Ankilingo?", "A spaced repetition app.");
        AddDesignTimeNote(deck, new Progress(ProgressState.NEW, 1), "Front of the card", "Back of the card");
        AddDesignTimeNote(deck, new Progress(ProgressState.BACKLOG, 7), "Another prompt", "Another answer");
        return deck;
    }

    private static void AddDesignTimeNote(Deck deck, Progress progress, string frontside, string backside)
    {
        Note note = Note.Create(frontside, backside);
        note.AddCard(note.GenerateCard(Guid.NewGuid(), progress, DateTimeOffset.UtcNow));
        deck.AddNote(note);
    }
}
