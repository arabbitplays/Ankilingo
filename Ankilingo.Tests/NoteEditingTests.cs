using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Modes.Hard;
using Ankilingo.Models.Modes.Session;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class NoteEditingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void NoteEditViewModel_SavesOnBackAndAutoSaveIsIdempotent()
    {
        var stores = new InMemoryStores();
        var note = new Note(Guid.NewGuid(), "Front", "Back", notes: "Notes");
        stores.Notes[note.Id] = note;
        Card card = new(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Front", "Back", notes: "Notes");
        stores.Cards[card.Id] = card;
        var service = TestServiceConfig.CreateNoteService(stores);
        Note? savedNote = null;
        int backCount = 0;

        var viewModel = new NoteEditViewModel(
            card,
            note,
            service,
            saved => savedNote = saved,
            () => backCount++);

        Assert.That(viewModel.Frontside, Is.EqualTo("Front"));
        Assert.That(viewModel.Backside, Is.EqualTo("Back"));
        Assert.That(viewModel.Notes, Is.EqualTo("Notes"));
        Assert.That(viewModel.HasUnsavedChanges, Is.False);

        viewModel.Frontside = "Edited front";
        viewModel.Backside = "Edited back";
        viewModel.Notes = "Edited notes";
        Assert.That(viewModel.HasUnsavedChanges, Is.True);

        viewModel.BackCommand.Execute(null);

        Assert.That(savedNote, Is.Not.Null);
        Assert.That(savedNote!.Frontside, Is.EqualTo("Edited front"));
        Assert.That(stores.Notes[note.Id].Notes, Is.EqualTo("Edited notes"));
        Assert.That(stores.Cards[card.Id].Frontside, Is.EqualTo("Edited front"));
        Assert.That(card.Notes, Is.EqualTo("Edited notes"));
        Assert.That(backCount, Is.EqualTo(1));
        Assert.That(viewModel.HasUnsavedChanges, Is.False);

        // Leaving the view afterwards (detach triggers Save) must not save twice.
        viewModel.Save();
        Assert.That(backCount, Is.EqualTo(1));
    }

    [Test]
    public void NoteEditViewModel_ShowsAnErrorInsteadOfSavingANoteDeletedMeanwhile()
    {
        var stores = new InMemoryStores();
        var deck = Deck.Create("Deck");
        stores.Decks[deck.Id] = deck;
        var note = new Note(Guid.NewGuid(), "Front", "Back", notes: "Notes");
        Card card = note.GenerateCard();
        stores.AddCardToDeck(deck, card);
        var service = TestServiceConfig.CreateNoteService(stores);
        int backCount = 0;
        var viewModel = new NoteEditViewModel(card, note, service, _ => { }, () => backCount++, deck);
        viewModel.Frontside = "Edited front";

        service.DeleteNote(note.Id);
        viewModel.BackCommand.Execute(null);

        Assert.That(viewModel.HasError, Is.True);
        Assert.That(viewModel.ErrorMessage, Is.EqualTo(NoteEditViewModel.NoteDeletedError));
        Assert.That(backCount, Is.Zero, "The editor stays open so the error can be read.");
        Assert.That(stores.Notes, Does.Not.ContainKey(note.Id), "The deleted note must not come back.");
        Assert.That(stores.Cards, Does.Not.ContainKey(card.Id));
        Assert.That(deck.HasNote(note.Id), Is.False);

        viewModel.BackCommand.Execute(null);

        Assert.That(backCount, Is.EqualTo(1), "Pressing Back again leaves without the changes.");
    }

    [Test]
    public void NoteService_ApplyNoteUpdate_ThrowsForANoteThatNoLongerExists()
    {
        var stores = new InMemoryStores();
        var service = TestServiceConfig.CreateNoteService(stores);
        Card orphan = new Note(Guid.NewGuid(), "Front", "Back").GenerateCard();

        Assert.Throws<InvalidOperationException>(() =>
            service.ApplyNoteUpdate(orphan, "New front", "New back", "New notes"));
        Assert.That(stores.Notes, Is.Empty);
        Assert.That(stores.Cards, Is.Empty);
    }

    [Test]
    public void NoteEditViewModel_AutoSavePersistsWithoutNavigatingBack()
    {
        var stores = new InMemoryStores();
        var note = new Note(Guid.NewGuid(), "Front", "Back", notes: "Notes");
        stores.Notes[note.Id] = note;
        Card card = new(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Front", "Back", notes: "Notes");
        stores.Cards[card.Id] = card;
        var service = TestServiceConfig.CreateNoteService(stores);
        Note? savedNote = null;
        int backCount = 0;
        var viewModel = new NoteEditViewModel(
            card,
            note,
            service,
            saved => savedNote = saved,
            () => backCount++);

        viewModel.Frontside = "Auto saved";
        viewModel.Save();

        Assert.That(savedNote, Is.Not.Null);
        Assert.That(stores.Notes[note.Id].Frontside, Is.EqualTo("Auto saved"));
        Assert.That(stores.Cards[card.Id].Frontside, Is.EqualTo("Auto saved"));
        Assert.That(backCount, Is.Zero);
    }

    [Test]
    public void StandardGameViewModel_EditAndDeleteCommandsInvokeCallbacksAndRefreshCurrentCard()
    {
        var stores = new InMemoryStores();
        var note = new Note(Guid.NewGuid(), "Front", "Back", notes: "Notes");
        stores.Notes[note.Id] = note;
        Card first = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2), Now, "Front", "Back", notes: "Notes");
        Card second = new(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 2), Now, "Second front", "Second back");
        stores.Cards[first.Id] = first;
        stores.Cards[second.Id] = second;
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var service = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var runner = new StandardModeRunner(
            new StandardModeSession([first, second], []),
            new ProgressService(),
            new CardService(TimeProvider.System, stores));
        pipeline.Registry.Register(new DelegateSynchronizer(
            cardId => runner.RemoveCards(new[] { cardId }),
            card => runner.UpdateCards(new[] { card })));
        Card? edited = null;
        Card? deleted = null;
        bool finished = false;
        var viewModel = new StandardGameViewModel(
            runner,
            () => finished = true,
            editNote: card => edited = card,
            deleteNote: card => deleted = card);
        pipeline.Updater.SessionsUpdated += () => viewModel.RefreshCurrentCard();

        viewModel.EditNoteCommand.Execute(null);
        Assert.That(edited, Is.SameAs(first));

        viewModel.DeleteNoteCommand.Execute(null);
        Assert.That(deleted, Is.SameAs(first));

        service.UpdateNote(first, "New front", "New back", "New notes");

        Assert.That(viewModel.Frontside, Is.EqualTo("New front"));
        Assert.That(viewModel.Backside, Is.EqualTo("New back"));
        Assert.That(viewModel.Notes, Is.EqualTo("New notes"));
        Assert.That(runner.IsFinished(), Is.False);
        Assert.That(runner.TotalCards, Is.EqualTo(2));

        service.DeleteNote(note.Id);

        Assert.That(viewModel.Frontside, Is.EqualTo("Second front"));
        Assert.That(viewModel.Backside, Is.EqualTo("Second back"));
        Assert.That(finished, Is.False);
    }

    [Test]
    public void HardModeGameViewModel_EditAndDeleteCommandsInvokeCallbacksAndRefreshCurrentCard()
    {
        var stores = new InMemoryStores();
        var note = new Note(Guid.NewGuid(), "Front", "Back", notes: "Notes");
        stores.Notes[note.Id] = note;
        Card first = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2), Now, "Front", "Back", notes: "Notes");
        Card second = new(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 2), Now, "Second front", "Second back");
        stores.Cards[first.Id] = first;
        stores.Cards[second.Id] = second;
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var service = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var runner = new HardModeRunner(new HardModeSession([first, second], new Random(1)));
        pipeline.Registry.Register(new DelegateSynchronizer(
            cardId => runner.RemoveCards(new[] { cardId }),
            card => runner.UpdateCards(new[] { card })));
        Card? edited = null;
        Card? deleted = null;
        var viewModel = new HardModeGameViewModel(
            runner,
            () => { },
            card => edited = card,
            card => deleted = card);
        pipeline.Updater.SessionsUpdated += () => viewModel.RefreshCurrentCard();

        viewModel.EditNoteCommand.Execute(null);
        Assert.That(edited, Is.SameAs(first));

        viewModel.DeleteNoteCommand.Execute(null);
        Assert.That(deleted, Is.SameAs(first));

        service.UpdateNote(first, "New front", "New back", "New notes");

        Assert.That(viewModel.Frontside, Is.EqualTo("New front"));
        Assert.That(viewModel.Backside, Is.EqualTo("New back"));
        Assert.That(viewModel.Notes, Is.EqualTo("New notes"));
        Assert.That(runner.IsFinished(), Is.False);

        service.DeleteNote(note.Id);

        Assert.That(viewModel.Frontside, Is.EqualTo("Second front"));
        Assert.That(viewModel.Backside, Is.EqualTo("Second back"));
        Assert.That(runner.IsFinished(), Is.False);
    }

    [Test]
    public void DeckViewModel_CardItemsInvokeEditAndDeleteCallbacks()
    {
        var deck = Deck.Create("Deck");
        Card card = new(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), Now, "Front", "Back");
        var note = new Note(card.NoteId, card.Frontside, card.Backside);
        note.AddCard(card);
        deck.AddNote(note);
        Card? edited = null;
        Card? deleted = null;
        var viewModel = new DeckViewModel(
            deck,
            new ProgressService(),
            () => { },
            item => edited = item,
            item => deleted = item);

        viewModel.Cards[0].EditCommand.Execute(null);
        viewModel.Cards[0].DeleteCommand.Execute(null);

        Assert.That(edited, Is.SameAs(card));
        Assert.That(deleted, Is.SameAs(card));
    }

    [Test]
    public void MainViewModel_StandardSession_EditNoteReturnsToSameSessionWithoutInterruptingIt()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);

        Deck deck = CreateUnlockedDeck(stores, Now.AddMinutes(-2), Now.AddMinutes(-1));
        Card first = deck.Cards[0];
        Card second = deck.Cards[1];
        var sessionService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);
        var matchingService = TestServiceConfig.CreateMatchingService(
            collectionService, clock, new Random(1), stores,
            pipeline.Queue, pipeline.Registry);
        var main = new MainViewModel(
            collectionService,
            progressService,
            null,
            sessionService,
            matchingService: matchingService,
            noteService: noteService,
            eventQueue: pipeline.Queue,
            sessionUpdater: pipeline.Updater);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartStandardCommand.Execute(null);
        var game = (StandardGameViewModel)main.CurrentViewModel;
        Assert.That(game.Frontside, Is.EqualTo("First front"));

        game.EditNoteCommand.Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<NoteEditViewModel>());
        var editor = (NoteEditViewModel)main.CurrentViewModel;
        Assert.That(editor.Frontside, Is.EqualTo("First front"));
        Assert.That(editor.Backside, Is.EqualTo("First back"));
        Assert.That(editor.Notes, Is.EqualTo("First notes"));

        editor.Frontside = "Edited front";
        editor.Backside = "Edited back";
        editor.Notes = "Edited notes";
        editor.BackCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.SameAs(game));
        Assert.That(game.Frontside, Is.EqualTo("Edited front"));
        Assert.That(game.Backside, Is.EqualTo("Edited back"));
        Assert.That(game.Notes, Is.EqualTo("Edited notes"));
        Assert.That(game.CompletedCards, Is.Zero);
        Assert.That(game.TotalCards, Is.EqualTo(2));
        Assert.That(stores.Notes[first.NoteId].Frontside, Is.EqualTo("Edited front"));
        Assert.That(stores.Cards[first.Id].Frontside, Is.EqualTo("Edited front"));
        Assert.That(stores.Cards[first.Id].Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 2)));

        game.EditNoteCommand.Execute(null);
        editor = (NoteEditViewModel)main.CurrentViewModel;
        editor.Frontside = "Edited again";
        editor.BackCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.SameAs(game));
        Assert.That(game.Frontside, Is.EqualTo("Edited again"));
        Assert.That(stores.Notes[first.NoteId].Frontside, Is.EqualTo("Edited again"));

        game.DeleteNoteCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.SameAs(game));
        Assert.That(game.Frontside, Is.EqualTo(second.Frontside));
        Assert.That(game.Backside, Is.EqualTo(second.Backside));
        Assert.That(stores.Notes.ContainsKey(first.NoteId), Is.False);
        Assert.That(stores.Cards.ContainsKey(first.Id), Is.False);
        Assert.That(stores.Cards.ContainsKey(second.Id), Is.True);
        Assert.That(game.CompletedCards, Is.Zero);
    }

    [Test]
    public void MainViewModel_HardMode_EditAndDeleteKeepSessionRunning()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);

        Deck deck = CreateUnlockedDeck(stores, Now, Now);
        var sessionService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);
        var matchingService = TestServiceConfig.CreateMatchingService(
            collectionService, clock, new Random(1), stores,
            pipeline.Queue, pipeline.Registry);
        var hardModeService = TestServiceConfig.CreateHardModeService(
            collectionService, new Random(1), stores,
            pipeline.Queue, pipeline.Registry);
        var main = new MainViewModel(
            collectionService,
            progressService,
            null,
            sessionService,
            matchingService: matchingService,
            hardModeService: hardModeService,
            noteService: noteService,
            eventQueue: pipeline.Queue,
            sessionUpdater: pipeline.Updater);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartHardModeCommand.Execute(null);
        var game = (HardModeGameViewModel)main.CurrentViewModel;
        Card current = deck.Cards.Single(card => card.Frontside == game.Frontside);
        Card remaining = deck.Cards.Single(card => card.Id != current.Id);

        game.EditNoteCommand.Execute(null);
        var editor = (NoteEditViewModel)main.CurrentViewModel;
        editor.Frontside = "Hard edited";
        editor.Backside = "Hard back";
        editor.Notes = "Hard notes";
        editor.BackCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.SameAs(game));
        Assert.That(game.Frontside, Is.EqualTo("Hard edited"));
        Assert.That(game.Backside, Is.EqualTo("Hard back"));
        Assert.That(game.Notes, Is.EqualTo("Hard notes"));
        Assert.That(stores.Cards[current.Id].Frontside, Is.EqualTo("Hard edited"));
        Assert.That(game.CompletedCards, Is.Zero);

        game.DeleteNoteCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.SameAs(game));
        Assert.That(game.Frontside, Is.EqualTo(remaining.Frontside));
        Assert.That(stores.Cards.ContainsKey(current.Id), Is.False);
        Assert.That(stores.Cards.ContainsKey(remaining.Id), Is.True);
        Assert.That(game.CompletedCards, Is.Zero);
        Assert.That(game.TotalCards, Is.EqualTo(1));
    }

    [Test]
    public void MainViewModel_DeckView_EditsAndDeletesNotesAndRefreshesCards()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var collectionService = TestServiceConfig.CreateCollectionService(stores);
        var progressService = new ProgressService(clock);
        var noteService = TestServiceConfig.CreateNoteService(stores);
        Deck deck = CreateUnlockedDeck(stores, Now, Now);
        Card first = deck.Cards[0];
        var main = new MainViewModel(
            collectionService,
            progressService,
            null,
            noteService: noteService);

        main.OpenLearningCommand.Execute(null);
        var deckMain = (DeckMainViewModel)main.CurrentViewModel;
        deckMain.Decks[0].OpenDeckCommand.Execute(null);
        var deckView = (DeckViewModel)main.CurrentViewModel;
        Assert.That(deckView.Cards, Has.Count.EqualTo(2));

        deckView.Cards[0].EditCommand.Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<NoteEditViewModel>());
        var editor = (NoteEditViewModel)main.CurrentViewModel;
        editor.Frontside = "Deck edited";
        editor.Notes = "Deck note";
        editor.BackCommand.Execute(null);

        deckView = (DeckViewModel)main.CurrentViewModel;
        Assert.That(deckView.Cards[0].Frontside, Is.EqualTo("Deck edited"));
        Assert.That(deckView.Cards[0].Notes, Is.EqualTo("Deck note"));
        Assert.That(stores.Cards[first.Id].Frontside, Is.EqualTo("Deck edited"));

        deckView.Cards[0].DeleteCommand.Execute(null);

        deckView = (DeckViewModel)main.CurrentViewModel;
        Assert.That(deckView.Cards, Has.Count.EqualTo(1));
        Assert.That(deckView.Cards[0].Frontside, Is.EqualTo("Second front"));
        Assert.That(stores.Cards.ContainsKey(first.Id), Is.False);
    }

    private static Deck CreateUnlockedDeck(InMemoryStores stores, DateTimeOffset firstDue, DateTimeOffset secondDue)
    {
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();

        var firstNote = new Note(Guid.NewGuid(), "First front", "First back", notes: "First notes");
        var secondNote = new Note(Guid.NewGuid(), "Second front", "Second back", notes: "Second notes");
        stores.Notes[firstNote.Id] = firstNote;
        stores.Notes[secondNote.Id] = secondNote;

        Card first = new(
            Guid.NewGuid(), firstNote.Id, new Progress(ProgressState.BACKLOG, 2), firstDue,
            firstNote.Frontside, firstNote.Backside, notes: firstNote.Notes);
        Card second = new(
            Guid.NewGuid(), secondNote.Id, new Progress(ProgressState.BACKLOG, 2), secondDue,
            secondNote.Frontside, secondNote.Backside, notes: secondNote.Notes);
        stores.Cards[first.Id] = first;
        stores.Cards[second.Id] = second;
        firstNote.AddCard(first);
        secondNote.AddCard(second);
        deck.AddNote(firstNote);
        deck.AddNote(secondNote);
        stores.Decks[deck.Id] = deck;
        return deck;
    }

    private sealed class DelegateSynchronizer(
        Action<Guid>? deleteCard = null,
        Action<Card>? editCard = null) : ISessionSynchronizer
    {
        public void DeleteCard(Guid cardId) => deleteCard?.Invoke(cardId);
        public void EditCard(Card card) => editCard?.Invoke(card);
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public TestTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
