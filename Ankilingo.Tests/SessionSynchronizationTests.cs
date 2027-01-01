using System.Collections.Generic;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Modes.Hard;
using Ankilingo.Models.Modes.Matching;
using Ankilingo.Models.Modes.Session;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class SessionSynchronizationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void NoteService_PublishesEventsAfterPersistence()
    {
        var stores = new InMemoryStores();
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(message =>
        {
            if (message is NoteCreated created)
            {
                Assert.That(stores.Notes, Contains.Key(created.Note.Id));
                Assert.That(stores.Cards, Contains.Key(created.Cards[0].Id));
            }
            else if (message is NoteDeleted deleted)
            {
                Assert.That(stores.Notes, Does.Not.ContainKey(deleted.NoteId));
                Assert.That(stores.Cards.Keys, Does.Not.Contain(deleted.CardIds[0]));
            }

            events.Add(message);
        });

        var deck = Deck.Create("Unlocked");
        deck.Unlock();
        stores.Upsert(deck);
        var noteService = TestServiceConfig.CreateNoteService(stores, queue);

        Note note = noteService.CreateNote(deck, "Front", "Back", NoteType.Simple, "Notes");
        Card card = note.Cards[0];
        noteService.ApplyNoteUpdate(card, "Edited front", "Edited back", "Edited notes");

        var target = Deck.Create("Target");
        target.Unlock();
        noteService.MoveNoteToDeck(note.Id, target);

        noteService.DeleteNote(note.Id);

        Assert.That(events.Select(message => message.GetType()), Is.EqualTo(new[]
        {
            typeof(NoteCreated),
            typeof(NoteEdited),
            typeof(NoteMoved),
            typeof(NoteDeleted)
        }));
        Assert.That(((NoteEdited)events[1]).Result.UpdatedCards.Select(updated => updated.Id),
            Is.EqualTo(new[] { card.Id }));
        Assert.That(((NoteMoved)events[2]).TargetDeckId, Is.EqualTo(target.Id));
        Assert.That(((NoteDeleted)events[3]).CardIds, Is.EqualTo(new[] { card.Id }));
    }

    [Test]
    public void DeckService_PublishesCreateRenameDeleteEvents()
    {
        var stores = new InMemoryStores();
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(DeckCreated), typeof(DeckRenamed), typeof(DeckDeleted));
        var deckService = TestServiceConfig.CreateDeckService(stores, queue);

        Deck parent = deckService.CreateDeck("Parent");
        Deck child = deckService.CreateDeck("Parent" + DeckHierarchy.Separator + "Child");
        Assert.That(deckService.TryRenameDeck(parent.Id, "Renamed", out string? error), Is.True);
        Assert.That(error, Is.Null);

        var note = new Note(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        var card = new Card(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Front", "Back");
        stores.Cards[card.Id] = card;
        stores.AddCardToDeck(parent, card);

        DeckDeletionResult result = deckService.DeleteDeck(parent.Id);

        Assert.That(events.Select(message => message.GetType()), Is.EqualTo(new[]
        {
            typeof(DeckCreated),
            typeof(DeckCreated),
            typeof(DeckRenamed),
            typeof(DeckDeleted)
        }));
        var renamed = (DeckRenamed)events[2];
        Assert.That(renamed.DeckIds, Is.EquivalentTo(new[] { parent.Id, child.Id }));
        Assert.That(renamed.OldPath, Is.EqualTo("Parent"));
        Assert.That(renamed.NewPath, Is.EqualTo("Renamed"));
        var deleted = (DeckDeleted)events[3];
        Assert.That(deleted.DeckId, Is.EqualTo(parent.Id));
        Assert.That(deleted.Result.RemovedCardIds, Is.EqualTo(new[] { card.Id }));
        Assert.That(deleted.Result.RemovedNoteIds, Is.EqualTo(new[] { note.Id }));
        Assert.That(stores.Decks, Does.Not.ContainKey(parent.Id));
        Assert.That(stores.Cards, Does.Not.ContainKey(card.Id));
        Assert.That(stores.Notes, Does.Not.ContainKey(note.Id));
    }

    [Test]
    public void CollectionService_UnlockPublishesDeckUpdatedAfterUpsert()
    {
        var stores = new InMemoryStores();
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(message =>
        {
            if (message is DeckUpdated updated)
            {
                Assert.That(stores.Decks[updated.Deck.Id].State, Is.EqualTo(DeckState.UNLOCKED));
            }

            events.Add(message);
        }, typeof(DeckUpdated));

        Deck deck = Deck.Create("Locked");
        stores.Upsert(deck);
        var service = TestServiceConfig.CreateCollectionService(stores, queue);
        Collection collection = service.LoadCollection();

        service.UnlockNextDeck(collection);

        var updated = (DeckUpdated)events.Single();
        Assert.That(updated.Deck.Id, Is.EqualTo(deck.Id));
        Assert.That(updated.Deck.State, Is.EqualTo(DeckState.UNLOCKED));
    }

    [Test]
    public void ImportCommitter_PublishesCollectionImportedAfterCommit()
    {
        var stores = new InMemoryStores();
        var queue = new EventMessageQueue();
        var mapper = new AnkiIdMapper(stores);
        mapper.Add("mapping", Guid.NewGuid());
        var committer = new ImportCommitter(stores, stores, stores, queue, stores);
        var events = new List<EventMessage>();
        var deck = Deck.Create("Imported");
        var note = new Note(Guid.NewGuid(), "Front", "Back");
        var card = new Card(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Front", "Back");
        queue.Subscribe(message =>
        {
            if (message is CollectionImported)
            {
                Assert.That(stores.AnkiIds, Has.Count.EqualTo(1));
                Assert.That(stores.Cards, Contains.Key(card.Id));
                Assert.That(stores.Notes, Contains.Key(note.Id));
                Assert.That(stores.Decks, Contains.Key(deck.Id));
            }

            events.Add(message);
        }, typeof(CollectionImported));
        note.AddCard(card);
        deck.AddNote(note);
        var result = new ImportResult(
            new Dictionary<string, Deck> { ["d"] = deck },
            new Dictionary<string, Note> { ["n"] = note },
            new Dictionary<string, Card> { ["c"] = card },
            1, 1, 0, 0, 1, 1);

        committer.Commit(new Collection(), result, mapper);

        var imported = (CollectionImported)events.Single();
        Assert.That(imported.AddedCards.Select(added => added.Id), Is.EqualTo(new[] { card.Id }));
        Assert.That(imported.Decks.Select(importedDeck => importedDeck.Id), Is.EqualTo(new[] { deck.Id }));
    }

    [Test]
    public void SessionUpdater_RunsAllSynchronizersThenRaisesUpdated()
    {
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var calls = new List<string>();
        pipeline.Updater.SessionsUpdated += () => calls.Add("updated");
        pipeline.Registry.Register(new DelegateSynchronizer(
            _ => calls.Add("first:delete"),
            _ => calls.Add("first:edit")));
        pipeline.Registry.Register(new DelegateSynchronizer(
            _ => calls.Add("second:delete"),
            _ => calls.Add("second:edit")));
        Note note = new(Guid.NewGuid(), "Front", "Back");
        Card card = new(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Front", "Back");
        Guid removedId = Guid.NewGuid();

        pipeline.Queue.Publish(new NoteCreated(note, new[] { card }));
        Assert.That(calls, Is.EqualTo(new[] { "updated" }));

        calls.Clear();
        pipeline.Queue.Publish(new NoteEdited(
            new NoteUpdateResult(note, Array.Empty<Card>(), new[] { removedId })
            {
                UpdatedCards = new[] { card }
            }));
        Assert.That(calls, Is.EqualTo(new[]
        {
            "first:delete",
            "second:delete",
            "first:edit",
            "second:edit",
            "updated"
        }));

        calls.Clear();
        pipeline.Queue.Publish(new XpGained(1, 1, 0, 1, 1, false, 0));
        Assert.That(calls, Is.Empty);
    }

    [Test]
    public void SessionUpdater_UnpacksEventsIntoCardDeletesAndEditsOnly()
    {
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var deleted = new List<Guid>();
        var edited = new List<Guid>();
        pipeline.Registry.Register(new DelegateSynchronizer(
            cardId => deleted.Add(cardId),
            card => edited.Add(card.Id)));
        Note note = new(Guid.NewGuid(), "Front", "Back");
        Card existing = new(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Front", "Back");
        Card created = new(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Reverse", "Front");
        Guid removed = Guid.NewGuid();

        pipeline.Queue.Publish(new NoteEdited(
            new NoteUpdateResult(note, new[] { created }, new[] { removed })
            {
                UpdatedCards = new[] { existing }
            }));
        Assert.That(deleted, Is.EqualTo(new[] { removed }));
        Assert.That(edited, Is.EqualTo(new[] { existing.Id }));

        deleted.Clear();
        edited.Clear();
        pipeline.Queue.Publish(new NoteDeleted(note.Id, new[] { existing.Id, created.Id }));
        Assert.That(deleted, Is.EqualTo(new[] { existing.Id, created.Id }));
        Assert.That(edited, Is.Empty);

        deleted.Clear();
        pipeline.Queue.Publish(new DeckDeleted(
            Guid.NewGuid(),
            new DeckDeletionResult(new[] { existing.Id }, new[] { note.Id })));
        Assert.That(deleted, Is.EqualTo(new[] { existing.Id }));
        Assert.That(edited, Is.Empty);

        deleted.Clear();
        Deck locked = CreateDeck(stores, "Locked", false, existing);
        pipeline.Queue.Publish(new DeckUpdated(locked));
        Assert.That(deleted, Is.EqualTo(new[] { existing.Id }));

        deleted.Clear();
        edited.Clear();
        pipeline.Queue.Publish(new CollectionImported(
            new[] { removed },
            new[] { note.Id },
            new[] { created },
            new[] { existing },
            Array.Empty<Deck>()));
        Assert.That(deleted, Is.EqualTo(new[] { removed }));
        Assert.That(edited, Is.EqualTo(new[] { existing.Id }));
    }

    [Test]
    public void StandardModeService_SynchronizesEditDeleteCreateAndDeckDeletion()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var standardService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);
        var deckService = TestServiceConfig.CreateDeckService(stores, pipeline.Queue);

        Note firstNote = new(Guid.NewGuid(), "First", "Back", notes: "Notes");
        Note secondNote = new(Guid.NewGuid(), "Second", "Back", notes: "Notes");
        stores.Notes[firstNote.Id] = firstNote;
        stores.Notes[secondNote.Id] = secondNote;
        Card first = new(Guid.NewGuid(), firstNote.Id, new Progress(ProgressState.BACKLOG, 3), Now.AddMinutes(-2), "First", "Back");
        Card second = new(Guid.NewGuid(), secondNote.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddMinutes(-1), "Second", "Back");
        stores.Cards[first.Id] = first;
        stores.Cards[second.Id] = second;
        Deck deck = CreateDeck(stores, "Unlocked", true, first, second);

        StandardModeRunner runner = standardService.CreateSessionRunner()!;
        Assert.That(runner.CurrentCard, Is.Null);
        runner.PickNewCard();
        Assert.That(runner.CurrentCard!.Id, Is.EqualTo(first.Id));

        noteService.ApplyNoteUpdate(first, "Edited first", "Edited back", "Edited notes");
        Assert.That(runner.CurrentCard!.Frontside, Is.EqualTo("Edited first"));
        Assert.That(runner.CurrentCard.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 3)));

        noteService.DeleteNote(firstNote.Id);
        Assert.That(runner.CurrentCard, Is.Null);
        Assert.That(runner.TotalCards, Is.EqualTo(1));

        noteService.CreateNote(deck, "Created", "Created back", NoteType.Simple, string.Empty);
        Assert.That(runner.TotalCards, Is.EqualTo(1));

        DeckDeletionResult deletion = deckService.DeleteDeck(deck.Id);
        Assert.That(deletion.RemovedCardIds, Contains.Item(second.Id));
        Assert.That(runner.IsFinished(), Is.True);
    }

    [Test]
    public void StandardModeService_TypeEditDoesNotAddCreatedCardAndPreservesExistingCard()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var standardService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);

        Note note = new(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        Card forward = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 4), Now.AddMinutes(-1), "Front", "Back");
        stores.Cards[forward.Id] = forward;
        Deck deck = CreateDeck(stores, "Unlocked", true, forward);
        StandardModeRunner runner = standardService.CreateSessionRunner()!;
        runner.PickNewCard();

        NoteUpdateResult result = noteService.ApplyNoteUpdate(
            forward, "New front", "New back", "Notes", NoteType.BothDirections, deck);

        Assert.That(result.CreatedCards, Has.Count.EqualTo(1));
        Assert.That(result.Note.Id, Is.EqualTo(note.Id));
        Assert.That(result.UpdatedCards.Select(card => card.Id), Is.EqualTo(new[] { forward.Id }));
        Assert.That(forward.Id, Is.EqualTo(runner.CurrentCard!.Id));
        Assert.That(forward.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 4)));
        Assert.That(runner.CurrentCard.Frontside, Is.EqualTo("New front"));
        Assert.That(runner.TotalCards, Is.EqualTo(1));
        Assert.That(stores.Cards, Contains.Key(result.CreatedCards[0].Id));
    }

    [Test]
    public void StandardModeService_TypeEditInLockedDeckDoesNotAddCreatedCard()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var standardService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);

        Note note = new(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        Card forward = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 3), Now.AddMinutes(-1), "Front", "Back");
        stores.Cards[forward.Id] = forward;
        CreateDeck(stores, "Unlocked", true, forward);
        StandardModeRunner runner = standardService.CreateSessionRunner()!;
        runner.PickNewCard();
        Deck locked = CreateDeck(stores, "Locked", false);

        // The editor moves the note before updating its type; the new card lands in the locked deck.
        noteService.MoveNoteToDeck(note.Id, locked);
        NoteUpdateResult result = noteService.ApplyNoteUpdate(
            forward, "New front", "New back", "Notes", NoteType.BothDirections, locked);

        Assert.That(result.CreatedCards, Has.Count.EqualTo(1));
        Assert.That(runner.TotalCards, Is.Zero);
        Assert.That(stores.Decks[locked.Id].Cards.Select(linked => linked.Id), Does.Contain(result.CreatedCards[0].Id));
    }

    [Test]
    public void StandardModeService_MoveFromUnlockedToLockedRemovesCards()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var standardService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);

        Note note = new(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        Card card = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 3), Now.AddMinutes(-1), "Front", "Back");
        stores.Cards[card.Id] = card;
        CreateDeck(stores, "Unlocked", true, card);
        StandardModeRunner runner = standardService.CreateSessionRunner()!;
        runner.PickNewCard();
        Deck locked = CreateDeck(stores, "Locked", false);

        noteService.MoveNoteToDeck(note.Id, locked);

        Assert.That(runner.CurrentCard, Is.Null);
        Assert.That(runner.TotalCards, Is.Zero);
        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(stores.Decks[locked.Id].Cards.Select(linked => linked.Id), Is.EqualTo(new[] { card.Id }));
    }

    [Test]
    public void StandardModeService_MoveBetweenLockedDecksKeepsCardInRunningSession()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var standardService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);

        Note note = new(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        Card card = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 3), Now.AddMinutes(-1), "Front", "Back");
        stores.Cards[card.Id] = card;
        Deck unlocked = CreateDeck(stores, "Unlocked", true, card);
        StandardModeRunner runner = standardService.CreateSessionRunner()!;
        runner.PickNewCard();

        // Simulate the deck becoming locked without pruning the already-running session.
        var nowLocked = new Deck(unlocked.Id, unlocked.Name, DeckState.LOCKED);
        stores.Decks[unlocked.Id] = nowLocked;
        stores.AddCardToDeck(nowLocked, stores.Cards[card.Id]);
        Deck targetLocked = CreateDeck(stores, "Other locked", false);

        noteService.MoveNoteToDeck(note.Id, targetLocked);

        Assert.That(runner.CurrentCard, Is.SameAs(card));
        Assert.That(runner.TotalCards, Is.EqualTo(1));
        Assert.That(stores.Decks[targetLocked.Id].Cards.Select(linked => linked.Id), Is.EqualTo(new[] { card.Id }));
    }

    [Test]
    public void HardModeService_SynchronizesEditsCreatesDeletesAndRelease()
    {
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var hardService = TestServiceConfig.CreateHardModeService(
            collectionService, new Random(1), stores,
            pipeline.Queue, pipeline.Registry);

        Note note = new(Guid.NewGuid(), "Hard front", "Hard back");
        stores.Notes[note.Id] = note;
        Card card = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddMinutes(-1), "Hard front", "Hard back", lapses: 5);
        stores.Cards[card.Id] = card;
        Deck deck = CreateDeck(stores, "Unlocked", true, card);
        HardModeRunner runner = hardService.CreateRunner()!;
        HardModePrompt prompt = runner.PickNewCard();

        noteService.ApplyNoteUpdate(card, "Edited hard", "Edited back", "Edited notes");
        Assert.That(prompt.Card.Frontside, Is.EqualTo("Edited hard"));
        Assert.That(prompt.Card.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 2)));

        Note created = noteService.CreateNote(deck, "New hard", "New back", NoteType.Simple, string.Empty);
        Assert.That(runner.TotalCards, Is.EqualTo(1));
        Assert.That(noteService.GetNote(created.Id), Is.Not.Null);

        noteService.DeleteNote(created.Id);
        Assert.That(runner.TotalCards, Is.EqualTo(1));

        noteService.DeleteNote(note.Id);
        Assert.That(runner.CurrentPrompt, Is.Null);
        Assert.That(runner.IsFinished(), Is.True);

        hardService.ReleaseRunner(runner);
        noteService.CreateNote(deck, "After release", "Back", NoteType.Simple, string.Empty);
        Assert.That(runner.TotalCards, Is.EqualTo(0));
    }

    [Test]
    public void MatchingService_SynchronizesEditsDeletesAndRelease()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var matchingService = TestServiceConfig.CreateMatchingService(
            collectionService, clock, new Random(1), stores,
            pipeline.Queue, pipeline.Registry);

        var cards = new List<Card>();
        var notes = new Dictionary<Guid, Note>();
        for (int i = 0; i < 6; i++)
        {
            Note note = new(Guid.NewGuid(), $"Front{i}", $"Back{i}");
            Card card = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddDays(1), note.Frontside, note.Backside);
            notes[card.Id] = note;
            stores.Notes[note.Id] = note;
            stores.Cards[card.Id] = card;
            cards.Add(card);
        }

        CreateDeck(stores, "Unlocked", true, cards.ToArray());
        MatchingRunner runner = matchingService.CreateMatchingRunner()!;
        MatchingOption visibleFront = runner.FrontSlots.First(option => option is not null)!;
        Card visibleCard = cards.Single(card => card.Id == visibleFront.CardId);
        Note visibleNote = notes[visibleCard.Id];

        noteService.ApplyNoteUpdate(
            visibleCard, "Updated front\nsecond line", "Updated back", "Updated notes");
        MatchingOption? updatedFront = runner.FrontSlots.SingleOrDefault(option => option?.CardId == visibleCard.Id);
        MatchingOption? updatedBack = runner.BackSlots.SingleOrDefault(option => option?.CardId == visibleCard.Id);
        Assert.That(updatedFront?.Text, Is.EqualTo("Updated front\nsecond line"));
        Assert.That(updatedBack?.Text, Is.EqualTo("Updated back"));

        noteService.DeleteNote(visibleNote.Id);
        Assert.That(runner.UsesAnyCard(new[] { visibleCard.Id }), Is.False);
        Assert.That(runner.TotalPairs, Is.EqualTo(5));
        Assert.That(runner.FrontSlots.All(option => option is not null), Is.True);
        Assert.That(runner.BackSlots.All(option => option is not null), Is.True);

        Card remainingCard = cards.First(card => card.Id != visibleCard.Id);
        matchingService.ReleaseRunner(runner);
        noteService.DeleteNote(remainingCard.NoteId);
        Assert.That(runner.UsesAnyCard(new[] { remainingCard.Id }), Is.True);
    }

    [Test]
    public void MatchingRunner_RemovingLastUnmatchedPairs_FinishesAndGrantsRewardOnce()
    {
        Guid matched = Guid.NewGuid();
        Guid unmatched = Guid.NewGuid();
        int rewards = 0;
        var runner = new MatchingRunner(
            new MatchingSession(
                [new MatchingPair(matched, "Front1", "Back1"), new MatchingPair(unmatched, "Front2", "Back2")],
                TimeSpan.FromMinutes(1),
                new TestTimeProvider(Now),
                new Random(1)),
            onSessionFinished: (pairs, streak) => ++rewards * 10);

        Assert.That(runner.Match(matched, matched), Is.EqualTo(MatchingResult.Correct));
        runner.RemoveCards([unmatched]);
        runner.RemoveCards([unmatched]);

        Assert.That(rewards, Is.EqualTo(1));
        Assert.That(runner.RewardCoinsGranted, Is.EqualTo(10));
        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(rewards, Is.EqualTo(1));
    }

    [Test]
    public void GameViewModels_DeferFinishWhenRefreshIsNotActive()
    {
        Card standardCard = new(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 2), Now, "Front", "Back");
        var standardRunner = new StandardModeRunner(
            new StandardModeSession([standardCard], []),
            new ProgressService(),
            new CardService(TimeProvider.System, new InMemoryStores()));
        bool standardFinished = false;
        var standardView = new StandardGameViewModel(standardRunner, () => standardFinished = true);

        standardRunner.RemoveCards(new[] { standardCard.Id });
        standardView.RefreshCurrentCard(isActive: false);
        Assert.That(standardFinished, Is.False);
        standardView.RefreshCurrentCard(isActive: true);
        Assert.That(standardFinished, Is.True);

        Card hardCard = new(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 2), Now, "Front", "Back");
        var hardRunner = new HardModeRunner(new HardModeSession([hardCard], new Random(1)));
        bool hardFinished = false;
        var hardView = new HardModeGameViewModel(hardRunner, () => hardFinished = true);
        hardView.ShowAnswerCommand.Execute(null);

        hardRunner.RemoveCards(new[] { hardCard.Id });
        hardView.RefreshCurrentCard(isActive: false);
        Assert.That(hardFinished, Is.False);
        hardView.RefreshCurrentCard(isActive: true);
        Assert.That(hardFinished, Is.True);

        Guid matchingId = Guid.NewGuid();
        var matchingRunner = new MatchingRunner(new MatchingSession(
            [new MatchingPair(matchingId, "Front", "Back")],
            TimeSpan.FromMinutes(1),
            new TestTimeProvider(Now),
            new Random(1),
            visiblePairCount: 1));
        bool matchingFinished = false;
        var matchingView = new MatchingGameViewModel(matchingRunner, () => matchingFinished = true);

        matchingRunner.RemoveCards(new[] { matchingId });
        matchingView.Refresh(isActive: false);
        Assert.That(matchingFinished, Is.False);
        matchingView.Refresh(isActive: true);
        Assert.That(matchingFinished, Is.True);
    }

    [Test]
    public void MainViewModel_BackgroundDeletionDoesNotNavigateOrCelebrateUntilReturningToGame()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);

        Note note = new(Guid.NewGuid(), "Only front", "Only back");
        stores.Notes[note.Id] = note;
        Card card = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddMinutes(-1), "Only front", "Only back");
        stores.Cards[card.Id] = card;
        CreateDeck(stores, "Unlocked", true, card);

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
        game.EditNoteCommand.Execute(null);
        ViewModelBase editor = main.CurrentViewModel;
        Assert.That(editor, Is.TypeOf<NoteEditViewModel>());

        noteService.DeleteNote(note.Id);

        Assert.That(main.CurrentViewModel, Is.SameAs(editor));
        Assert.That(main.Celebration.IsVisible, Is.False);

        ((NoteEditViewModel)editor).BackCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.True);
    }

    [Test]
    public void NoteEditViewModel_Save_MovesBeforeEditingAndPreservesProgress()
    {
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var note = new Note(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        Card card = new(
            Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 3), Now.AddDays(10),
            "Front", "Back", lapses: 4);
        stores.Cards[card.Id] = card;
        Deck source = CreateDeck(stores, "Source", true, card);
        Deck target = CreateDeck(stores, "Target", true);
        var events = new List<EventMessage>();
        pipeline.Queue.Subscribe(message =>
        {
            if (message is NoteMoved or NoteEdited)
                events.Add(message);
        });

        var editor = new NoteEditViewModel(card, note, noteService, _ => { }, () => { });
        editor.SelectedDeck = editor.AvailableDecks.Single(option => option.Id == target.Id);
        editor.Type = NoteType.BothDirections;
        editor.Frontside = "Edited front";

        editor.Save();

        Assert.That(events.Select(message => message.GetType()), Is.EqualTo(new[]
        {
            typeof(NoteMoved),
            typeof(NoteEdited)
        }));
        var moved = (NoteMoved)events[0];
        Assert.That(moved.TargetDeckId, Is.EqualTo(target.Id));
        var edited = (NoteEdited)events[1];
        Assert.That(edited.Result.CreatedCards, Has.Count.EqualTo(1));
        Assert.That(edited.Result.UpdatedCards.Select(updated => updated.Id), Is.EqualTo(new[] { card.Id }));
        Assert.That(stores.Cards[card.Id].Frontside, Is.EqualTo("Edited front"));
        Assert.That(stores.Cards[card.Id].Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 3)));
        Assert.That(stores.Cards[card.Id].Lapses, Is.EqualTo(4));
        Assert.That(stores.Decks[source.Id].Cards.Select(linked => linked.Id), Does.Not.Contain(card.Id));
        Assert.That(
            stores.Decks[target.Id].Cards.Select(linked => linked.Id),
            Is.EquivalentTo(new[] { card.Id, edited.Result.CreatedCards[0].Id }));
        Assert.That(editor.HasUnsavedChanges, Is.False);
    }

    [Test]
    public void NoteEditViewModel_Save_MoveToLockedDeckRemovesCardBeforeCreatingReverseCard()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var standardService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);

        var note = new Note(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        Card card = new(
            Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 3), Now.AddMinutes(-1),
            "Front", "Back", lapses: 2);
        stores.Cards[card.Id] = card;
        CreateDeck(stores, "Unlocked", true, card);
        StandardModeRunner runner = standardService.CreateSessionRunner()!;
        Assert.That(runner.PickNewCard().Id, Is.EqualTo(card.Id));
        Deck locked = CreateDeck(stores, "Locked", false);
        var events = new List<EventMessage>();
        pipeline.Queue.Subscribe(message =>
        {
            if (message is NoteMoved or NoteEdited)
                events.Add(message);
        });

        var editor = new NoteEditViewModel(card, note, noteService, _ => { }, () => { });
        editor.SelectedDeck = editor.AvailableDecks.Single(option => option.Id == locked.Id);
        editor.Type = NoteType.BothDirections;
        editor.Save();

        Assert.That(events.Select(message => message.GetType()), Is.EqualTo(new[]
        {
            typeof(NoteMoved),
            typeof(NoteEdited)
        }));
        var edited = (NoteEdited)events[1];
        Assert.That(edited.Result.CreatedCards, Has.Count.EqualTo(1));
        Assert.That(stores.Cards[card.Id].Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 3)));
        Assert.That(stores.Cards[card.Id].Lapses, Is.EqualTo(2));
        Assert.That(stores.Decks[locked.Id].Cards.Select(linked => linked.Id),
            Is.EquivalentTo(new[] { card.Id, edited.Result.CreatedCards[0].Id }));
        Assert.That(runner.CurrentCard, Is.Null);
        Assert.That(runner.TotalCards, Is.Zero);
    }

    [Test]
    public void MainViewModel_BackgroundDeckDeletionDefersStandardCompletionUntilReturningToGame()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var deckService = TestServiceConfig.CreateDeckService(stores, pipeline.Queue);

        Note firstNote = new(Guid.NewGuid(), "First", "Back");
        Note secondNote = new(Guid.NewGuid(), "Second", "Back");
        stores.Notes[firstNote.Id] = firstNote;
        stores.Notes[secondNote.Id] = secondNote;
        Card first = new(Guid.NewGuid(), firstNote.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddMinutes(-2), "First", "Back");
        Card second = new(Guid.NewGuid(), secondNote.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddMinutes(-1), "Second", "Back");
        Deck deck = CreateDeck(stores, "Unlocked", true, first, second);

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
            deckService: deckService,
            sessionUpdater: pipeline.Updater);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartStandardCommand.Execute(null);
        var game = (StandardGameViewModel)main.CurrentViewModel;
        game.EditNoteCommand.Execute(null);
        ViewModelBase editor = main.CurrentViewModel;
        Assert.That(editor, Is.TypeOf<NoteEditViewModel>());

        deckService.DeleteDeck(deck.Id);

        Assert.That(main.CurrentViewModel, Is.SameAs(editor));
        Assert.That(main.Celebration.IsVisible, Is.False);

        ((NoteEditViewModel)editor).BackCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.True);
    }

    [Test]
    public void MainViewModel_BackgroundDeckDeletionDefersHardModeCompletionUntilReturningToGame()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var deckService = TestServiceConfig.CreateDeckService(stores, pipeline.Queue);

        Note firstNote = new(Guid.NewGuid(), "First", "Back");
        Note secondNote = new(Guid.NewGuid(), "Second", "Back");
        stores.Notes[firstNote.Id] = firstNote;
        stores.Notes[secondNote.Id] = secondNote;
        Card first = new(Guid.NewGuid(), firstNote.Id, new Progress(ProgressState.BACKLOG, 2), Now, "First", "Back", lapses: 3);
        Card second = new(Guid.NewGuid(), secondNote.Id, new Progress(ProgressState.BACKLOG, 2), Now, "Second", "Back", lapses: 2);
        Deck deck = CreateDeck(stores, "Unlocked", true, first, second);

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
            deckService: deckService,
            sessionUpdater: pipeline.Updater);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartHardModeCommand.Execute(null);
        var game = (HardModeGameViewModel)main.CurrentViewModel;
        game.EditNoteCommand.Execute(null);
        ViewModelBase editor = main.CurrentViewModel;
        Assert.That(editor, Is.TypeOf<NoteEditViewModel>());

        deckService.DeleteDeck(deck.Id);

        Assert.That(main.CurrentViewModel, Is.SameAs(editor));
        Assert.That(main.Celebration.IsVisible, Is.False);

        ((NoteEditViewModel)editor).BackCommand.Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.True);
    }

    [Test]
    public void MainViewModel_BackgroundDeckDeletionRefreshesMatchingViewOnBackStackWithoutNavigating()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);
        var deckService = TestServiceConfig.CreateDeckService(stores, pipeline.Queue);

        var deletedDeckCards = new List<Card>();
        var keptDeckCards = new List<Card>();
        for (int i = 0; i < 6; i++)
        {
            Note note = new(Guid.NewGuid(), $"Front{i}", $"Back{i}");
            stores.Notes[note.Id] = note;
            Card card = new(
                Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddDays(10),
                note.Frontside, note.Backside);
            stores.Cards[card.Id] = card;
            if (i < 2)
                deletedDeckCards.Add(card);
            else
                keptDeckCards.Add(card);
        }

        Deck deletedDeck = CreateDeck(stores, "Deleted", true, deletedDeckCards.ToArray());
        CreateDeck(stores, "Kept", true, keptDeckCards.ToArray());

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
            deckService: deckService,
            sessionUpdater: pipeline.Updater);

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartMatchingCommand.Execute(null);
        var game = (MatchingGameViewModel)main.CurrentViewModel;
        main.ShowDecksCommand.Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<DeckMainViewModel>());

        DeckDeletionResult deletion = deckService.DeleteDeck(deletedDeck.Id);

        Assert.That(main.CurrentViewModel, Is.TypeOf<DeckMainViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.False);
        HashSet<Guid> deletedIds = deletion.RemovedCardIds.ToHashSet();
        Assert.That(deletedIds, Has.Count.EqualTo(2));
        Assert.That(game.FrontSlots.Where(slot => slot.CardId is not null)
            .All(slot => !deletedIds.Contains(slot.CardId!.Value)), Is.True);
        Assert.That(game.BackSlots.Where(slot => slot.CardId is not null)
            .All(slot => !deletedIds.Contains(slot.CardId!.Value)), Is.True);

        Assert.That(main.HandleEscape(), Is.True);

        Assert.That(main.CurrentViewModel, Is.SameAs(game));
        Assert.That(main.Celebration.IsVisible, Is.False);
    }

    [Test]
    public void CollectionImported_SynchronizesStandardHardAndMatchingRunners()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);

        Note victimStandardNote = new(Guid.NewGuid(), "Victim standard front", "Victim standard back");
        Note updatedMatchNote = new(Guid.NewGuid(), "Old match front", "Old match back");
        Note victimMatchNote = new(Guid.NewGuid(), "Victim match front", "Victim match back");
        foreach (Note note in new[] { victimStandardNote, updatedMatchNote, victimMatchNote })
            stores.Notes[note.Id] = note;

        Card victimStandard = new(
            Guid.NewGuid(), victimStandardNote.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddMinutes(-1),
            victimStandardNote.Frontside, victimStandardNote.Backside, lapses: 1);
        Card updatedMatch = new(
            Guid.NewGuid(), updatedMatchNote.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddDays(10),
            updatedMatchNote.Frontside, updatedMatchNote.Backside, lapses: 2);
        Card victimMatch = new(
            Guid.NewGuid(), victimMatchNote.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddDays(10),
            victimMatchNote.Frontside, victimMatchNote.Backside, lapses: 3);
        Deck deckD = CreateDeck(stores, "Deck D", true, victimStandard, updatedMatch, victimMatch);

        var keptCards = new List<Card>();
        for (int i = 0; i < 3; i++)
        {
            Note note = new(Guid.NewGuid(), $"Kept front {i}", $"Kept back {i}");
            stores.Notes[note.Id] = note;
            Card card = new(
                Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddDays(10),
                note.Frontside, note.Backside);
            keptCards.Add(card);
        }

        CreateDeck(stores, "Deck E", true, keptCards.ToArray());

        var standardService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, cardService, clock, stores,
            eventQueue: pipeline.Queue, sessionRegistry: pipeline.Registry);
        var hardService = TestServiceConfig.CreateHardModeService(
            collectionService, new Random(1), stores,
            pipeline.Queue, pipeline.Registry);
        var matchingService = TestServiceConfig.CreateMatchingService(
            collectionService, clock, new Random(1), stores,
            pipeline.Queue, pipeline.Registry);

        StandardModeRunner standardRunner = standardService.CreateSessionRunner()!;
        Assert.That(standardRunner.TotalCards, Is.EqualTo(1));
        Assert.That(standardRunner.PickNewCard().Id, Is.EqualTo(victimStandard.Id));
        HardModeRunner hardRunner = hardService.CreateRunner()!;
        Assert.That(hardRunner.TotalCards, Is.EqualTo(6));
        MatchingRunner matchingRunner = matchingService.CreateMatchingRunner()!;
        Assert.That(matchingRunner.TotalPairs, Is.EqualTo(5));

        var importedDeck = new Deck(deckD.Id, deckD.Name, DeckState.UNLOCKED);
        Note updatedNote = new(updatedMatchNote.Id, "Updated match front", "Updated match back");
        Card importedUpdated = new(
            updatedMatch.Id, updatedMatchNote.Id, new Progress(ProgressState.NEW, 0), Now,
            "Updated match front", "Updated match back");
        updatedNote.AddCard(importedUpdated);
        importedDeck.AddNote(updatedNote);
        Note addedNote = new(Guid.NewGuid(), "Added front", "Added back");
        Card addedCard = new(
            Guid.NewGuid(), addedNote.Id, Progress.Create(), Now, "Added front", "Added back");
        addedNote.AddCard(addedCard);
        importedDeck.AddNote(addedNote);
        var result = new ImportResult(
            new[] { importedDeck },
            new[] { updatedNote, addedNote },
            new[] { importedUpdated, addedCard },
            2, 2, 0, 0, 1, 1);

        Collection collection = collectionService.LoadCollection();
        var committer = new ImportCommitter(stores, stores, stores, pipeline.Queue, stores);
        committer.Commit(collection, result);

        Assert.That(standardRunner.CurrentCard, Is.Null);
        Assert.That(standardRunner.TotalCards, Is.Zero);
        Assert.That(standardRunner.IsFinished(), Is.True);
        Assert.That(hardRunner.TotalCards, Is.EqualTo(4));
        Assert.That(matchingRunner.TotalPairs, Is.EqualTo(4));
        Assert.That(
            matchingRunner.FrontSlots.SingleOrDefault(option => option?.CardId == updatedMatch.Id)?.Text,
            Is.EqualTo("Updated match front"));
        Assert.That(
            matchingRunner.BackSlots.SingleOrDefault(option => option?.CardId == updatedMatch.Id)?.Text,
            Is.EqualTo("Updated match back"));
    }

    [Test]
    public void MainViewModel_EscapeFromGamesReturnsToLearningWithoutCelebration()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        var pipeline = TestServiceConfig.CreateEventPipeline(stores);
        var collectionService = TestServiceConfig.CreateCollectionService(stores, pipeline.Queue);
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var noteService = TestServiceConfig.CreateNoteService(stores, pipeline.Queue);

        Note note = new(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        Card card = new(
            Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2), Now.AddDays(10),
            note.Frontside, note.Backside, lapses: 3);
        CreateDeck(stores, "Unlocked", true, card);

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
        var learning = (LearningViewModel)main.CurrentViewModel;
        learning.StartHardModeCommand.Execute(null);
        Assert.That(main.CurrentViewModel, Is.TypeOf<HardModeGameViewModel>());

        Assert.That(main.HandleEscape(), Is.True);

        Assert.That(main.CurrentViewModel, Is.TypeOf<LearningViewModel>());
        Assert.That(main.Celebration.IsVisible, Is.False);
    }

    private static Deck CreateDeck(InMemoryStores stores, string name, bool unlocked, params Card[] cards)
    {
        Deck deck = Deck.Create(name);
        if (unlocked)
            deck.Unlock();

        foreach (Card card in cards)
        {
            stores.Cards[card.Id] = card;
            stores.AddCardToDeck(deck, card);
        }

        stores.Upsert(deck);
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
