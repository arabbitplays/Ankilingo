using System;
using System.Collections.Generic;
using System.IO;
using Ankilingo.Import;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.helper;
using Ankilingo.Models.highscores;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Models.quests;
using Ankilingo.Persistence;
using Ankilingo.Services.Accounts;
using Ankilingo.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Ankilingo.Tests;

public class PersistenceStoreTests
{
    private string _dbPath = null!;
    private CollectionStore _collectionStore = null!;
    private CardStore _cardContentStore = null!;
    private CardProgressStore _cardProgressStore = null!;
    private Account _account = null!;
    private AccountContext _accountContext = null!;
    private AccountCardStore _cardStore = null!;
    private NoteStore _noteStore = null!;
    private DeckStore _deckStore = null!;
    private AnkiIdStore _ankiIdStore = null!;
    private AccountStore _accountStore = null!;
    private HelperStore _helperStore = null!;
    private QuestStore _questStore = null!;
    private HighscoreStore _highscoreStore = null!;

    [SetUp]
    public void SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"ankilingo-{Guid.NewGuid():N}.db");
        _collectionStore = new CollectionStore(_dbPath);
        _cardContentStore = new CardStore(_dbPath);
        _cardProgressStore = new CardProgressStore(_dbPath);
        _noteStore = new NoteStore(_dbPath);
        _deckStore = new DeckStore(_dbPath);
        _ankiIdStore = new AnkiIdStore(_dbPath);
        _accountStore = new AccountStore(_dbPath);
        _helperStore = new HelperStore(_dbPath);
        _questStore = new QuestStore(_dbPath);
        _highscoreStore = new HighscoreStore(_dbPath);

        _collectionStore.Initialize();
        _accountStore.Initialize();
        _cardContentStore.Initialize();
        _cardProgressStore.Initialize();
        _noteStore.Initialize();
        _deckStore.Initialize();
        _ankiIdStore.Initialize();
        _helperStore.Initialize();
        _questStore.Initialize();
        _highscoreStore.Initialize();
        _collectionStore.Upsert(new Collection());

        // Card reads and writes go through the account-scoped store, as in the app.
        _account = Account.Create("Logged in");
        _accountStore.Upsert(_account);
        _accountContext = TestAccounts.Context(_account.Id);
        _cardStore = CreateAccountCardStore(_accountContext);
    }

    private AccountCardStore CreateAccountCardStore(AccountContext accountContext) =>
        new(_cardContentStore, _cardProgressStore, accountContext);

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();
        foreach (string suffix in new[] { "", "-wal", "-shm" })
        {
            string path = _dbPath + suffix;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Test]
    public void MutedHelperStore_StoresMutedHelpersByAccountAndCascadesOnAccountDelete()
    {
        Account first = Account.Create("Alice");
        Account second = Account.Create("Bob");
        _accountStore.Upsert(first);
        _accountStore.Upsert(second);

        _helperStore.AddMutedHelper(first.Id, "lesson_halfway");
        _helperStore.AddMutedHelper(first.Id, "lesson_halfway");
        _helperStore.AddMutedHelper(second.Id, "other");

        Assert.That(_helperStore.IsMuted(first.Id, "lesson_halfway"), Is.True);
        Assert.That(_helperStore.IsMuted(first.Id, "other"), Is.False);
        Assert.That(
            _helperStore.ReadMutedHelpers(first.Id),
            Is.EquivalentTo(new[] { "lesson_halfway" }));
        Assert.That(
            _helperStore.ReadMutedHelpers(second.Id),
            Is.EquivalentTo(new[] { "other" }));

        _accountStore.Delete(first.Id);

        Assert.That(_helperStore.ReadMutedHelpers(first.Id), Is.Empty);
        Assert.That(
            _helperStore.ReadMutedHelpers(second.Id),
            Is.EquivalentTo(new[] { "other" }));
    }

    [Test]
    public void QuestStore_SaveAndReadWeek_RoundTripsInstancesAndReplacesWeek()
    {
        var weekStart = new DateOnly(2026, 12, 21);
        var otherWeek = new DateOnly(2026, 12, 28);
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();

        _questStore.SaveWeek(weekStart,
        [
            new StoredQuestInstance(firstId, 3),
            new StoredQuestInstance(secondId, 5, RewardClaimed: true),
        ]);
        _questStore.SaveWeek(otherWeek, [new StoredQuestInstance(firstId, 7)]);

        Assert.That(_questStore.ReadWeek(weekStart), Is.EquivalentTo(new[]
        {
            new StoredQuestInstance(firstId, 3),
            new StoredQuestInstance(secondId, 5, RewardClaimed: true),
        }));
        Assert.That(_questStore.ReadWeek(otherWeek), Is.EquivalentTo(new[]
        {
            new StoredQuestInstance(firstId, 7),
        }));

        _questStore.SaveWeek(weekStart, [new StoredQuestInstance(secondId, 9)]);
        Assert.That(_questStore.ReadWeek(weekStart), Is.EquivalentTo(new[]
        {
            new StoredQuestInstance(secondId, 9),
        }));
    }

    [Test]
    public void CardStore_UpsertAndRead_PreservesNonNullableDueUtc()
    {
        var due = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.FromHours(2));
        var card = new Card(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 3), due, "Front", "Back");

        _cardStore.Upsert(card);

        Card? loaded = _cardStore.Read(card.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.DueUtc, Is.EqualTo(due.ToUniversalTime()));
        Assert.That(loaded.Progress, Is.EqualTo(card.Progress));
        Assert.That(loaded.Frontside, Is.EqualTo("Front"));
        Assert.That(loaded.Backside, Is.EqualTo("Back"));
    }

    [Test]
    public void CardStore_UpsertAndRead_RoundTripsLapses()
    {
        var card = new Card(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Progress(ProgressState.BACKLOG, 2),
            new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero),
            "Front",
            "Back",
            lapses: 7);

        _cardStore.Upsert(card);

        Card? loaded = _cardStore.Read(card.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.Lapses, Is.EqualTo(7));

        _cardStore.Upsert(loaded.WithLapses(9));
        Assert.That(_cardStore.Read(card.Id)!.Lapses, Is.EqualTo(9));
    }

    [Test]
    public void CardStore_ReadAllDueBefore_ReturnsOnlyCardsDueAtOrBeforeTime()
    {
        var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        var early = CreateCard(now.AddMinutes(-1));
        var exact = CreateCard(now);
        var late = CreateCard(now.AddMinutes(1));
        foreach (var card in new[] { early, exact, late })
        {
            _cardStore.Upsert(card);
        }

        var due = _cardStore.ReadAllDueBefore(now);

        Assert.That(due.Select(card => card.Id), Is.EquivalentTo(new[] { early.Id, exact.Id }));
    }

    [Test]
    public void DeckStore_UpsertAndCardStore_ReadAllFromDeck_RoundTripsNotesAndTheirCards()
    {
        var (note1, card1) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var (note2, card2) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var (note3, card3) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        foreach (var note in new[] { note1, note2, note3 })
        {
            _noteStore.Upsert(note);
            _cardStore.Upsert(note.Cards[0]);
        }

        var deck = Deck.Create("Languages");
        deck.AddNote(note1);
        deck.AddNote(note2);
        _deckStore.Upsert(deck);

        Deck[] decks = _deckStore.ReadAll();
        Assert.That(decks, Has.Length.EqualTo(1));
        Assert.That(decks[0].Name, Is.EqualTo("Languages"));
        Assert.That(_cardStore.ReadAllFromDeck(deck.Id), Has.Count.EqualTo(2));
        Assert.That(_deckStore.ReadNoteIdsForDeck(deck.Id),
            Is.EquivalentTo(new[] { note1.Id, note2.Id }));

        deck.SetNotes([note2, note3]);
        _deckStore.Upsert(deck);

        var cards = _cardStore.ReadAllFromDeck(deck.Id);
        Assert.That(cards.Select(card => card.Id), Is.EquivalentTo(new[] { card2.Id, card3.Id }));
        Assert.That(_deckStore.ReadDeckIdsForNote(note1.Id), Is.Empty);
    }

    [Test]
    public void DeckStore_AddNoteToDeck_ReplacesExistingDeckAssignment()
    {
        var (note, _) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        _noteStore.Upsert(note);
        _cardStore.Upsert(note.Cards[0]);
        var firstDeck = Deck.Create("First");
        var secondDeck = Deck.Create("Second");
        _deckStore.EnsureDeck(firstDeck);
        _deckStore.EnsureDeck(secondDeck);

        _deckStore.AddNoteToDeck(firstDeck.Id, note.Id);
        _deckStore.AddNoteToDeck(secondDeck.Id, note.Id);

        Assert.That(_deckStore.ReadDeckIdsForNote(note.Id), Is.EqualTo(new[] { secondDeck.Id }));
        Assert.That(_deckStore.ReadNoteIdsForDeck(firstDeck.Id), Is.Empty);
        Assert.That(_deckStore.ReadNoteIdsForDeck(secondDeck.Id), Is.EqualTo(new[] { note.Id }));
    }

    [Test]
    public void CardStore_Delete_LeavesEmptyDeckForRemainingNote()
    {
        var (note, card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        _noteStore.Upsert(note);
        _cardStore.Upsert(card);

        var deck = Deck.Create("Languages");
        deck.AddNote(note);
        _deckStore.Upsert(deck);

        _cardStore.Delete(card.Id);

        Assert.That(_cardStore.Read(card.Id), Is.Null);
        Assert.That(_cardStore.ReadAllFromDeck(deck.Id), Is.Empty);
        Assert.That(_deckStore.ReadDeckIdsForNote(note.Id), Is.EqualTo(new[] { deck.Id }));
    }

    [Test]
    public void DeckStore_Delete_RemovesDeckAndItsAssociations()
    {
        var (note, card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        _noteStore.Upsert(note);
        _cardStore.Upsert(card);
        var deck = Deck.Create("Languages");
        deck.AddNote(note);
        _deckStore.Upsert(deck);

        _deckStore.Delete(deck.Id);

        Assert.That(_deckStore.ReadAll(), Is.Empty);
        Assert.That(_cardStore.Read(card.Id), Is.Not.Null);
        Assert.That(_cardStore.ReadAllFromDeck(deck.Id), Is.Empty);
        Assert.That(_deckStore.ReadDeckIdsForNote(note.Id), Is.Empty);
    }

    [Test]
    public void AnkiIdStore_AddAndReadAll_PreservesMapping()
    {
        var guid = Guid.NewGuid();
        _ankiIdStore.Add("12345", guid);
        _ankiIdStore.Add("12345", Guid.NewGuid());

        Dictionary<string, Guid> map = _ankiIdStore.ReadAll();

        Assert.That(map, Has.Count.EqualTo(1));
        Assert.That(map["12345"], Is.EqualTo(guid));
    }

    [Test]
    public void AnkiIdMapper_PersistsNewMappingsOnlyOnCommit()
    {
        var mapper = new AnkiIdMapper(_ankiIdStore);
        Assert.That(mapper.GetGuid("67890"), Is.Null);

        var guid = Guid.NewGuid();
        mapper.Add("67890", guid);
        Assert.That(_ankiIdStore.ReadAll(), Is.Empty);
        Assert.That(new AnkiIdMapper(_ankiIdStore).GetGuid("67890"), Is.Null);

        mapper.Commit();
        Assert.That(new AnkiIdMapper(_ankiIdStore).GetGuid("67890"), Is.EqualTo(guid));
    }

    [Test]
    public void AnkiIdMapper_DiscardPending_DropsUncommittedMappings()
    {
        var mapper = new AnkiIdMapper(_ankiIdStore);
        mapper.Add("67890", Guid.NewGuid());
        mapper.DiscardPending();

        Assert.That(mapper.GetGuid("67890"), Is.Null);
        Assert.That(_ankiIdStore.ReadAll(), Is.Empty);
    }

    [Test]
    public void CollectionService_LoadCollection_LoadsDecksWithNotesAndCards()
    {
        var (note, card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        _noteStore.Upsert(note);
        _cardStore.Upsert(card);
        var deck = Deck.Create("Languages");
        deck.AddNote(note);
        _deckStore.Upsert(deck);

        var service = new CollectionService(_deckStore, _cardStore, _noteStore, _collectionStore);
        var collection = service.LoadCollection();

        Assert.That(collection.Decks, Has.Count.EqualTo(1));
        Assert.That(collection.Decks[0].Name, Is.EqualTo("Languages"));
        Assert.That(collection.Decks[0].Notes, Has.Count.EqualTo(1));
        Assert.That(collection.Decks[0].Notes[0].Id, Is.EqualTo(note.Id));
        Assert.That(collection.Decks[0].Cards, Has.Count.EqualTo(1));
        Assert.That(collection.Decks[0].Cards[0].Id, Is.EqualTo(card.Id));
    }

    [Test]
    public void CollectionStore_UpsertReadAndDelete_RoundTripsCollections()
    {
        var collection = Collection.Create("Spanish");
        _collectionStore.Upsert(collection);
        collection.SetName("Spanish B1");
        _collectionStore.Upsert(collection);

        Collection? loaded = _collectionStore.Read(collection.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.Name, Is.EqualTo("Spanish B1"));
        Assert.That(_collectionStore.ReadAll().Select(item => item.Id), Contains.Item(collection.Id));

        _collectionStore.Delete(collection.Id);
        Assert.That(_collectionStore.Read(collection.Id), Is.Null);
    }

    [Test]
    public void DeckStore_ReadByCollection_OnlyReturnsDecksOfThatCollection()
    {
        var first = Collection.Create("First");
        var second = Collection.Create("Second");
        _collectionStore.Upsert(first);
        _collectionStore.Upsert(second);
        var firstDeck = Deck.Create("Languages", first.Id);
        var secondDeck = Deck.Create("Biology", second.Id);
        _deckStore.Upsert(firstDeck);
        _deckStore.Upsert(secondDeck);

        Assert.That(_deckStore.ReadByCollection(first.Id).Select(deck => deck.Id),
            Is.EqualTo(new[] { firstDeck.Id }));
        Assert.That(_deckStore.ReadByCollection(second.Id).Select(deck => deck.Id),
            Is.EqualTo(new[] { secondDeck.Id }));
        Assert.That(_deckStore.ReadByCollection(first.Id)[0].CollectionId, Is.EqualTo(first.Id));

        CollectionService service = new(_deckStore, _cardStore, _noteStore, _collectionStore);
        service.CreateCollection("Third");
        Collection loadedFirst = service.LoadCollection(first.Id);
        Assert.That(loadedFirst.Id, Is.EqualTo(first.Id));
        Assert.That(loadedFirst.Decks.Select(deck => deck.Id), Is.EqualTo(new[] { firstDeck.Id }));
    }

    [Test]
    public void HighscoreStore_IsScopedByCollectionAndCascadesOnCollectionDelete()
    {
        Account account = Account.Create("Alice");
        _accountStore.Upsert(account);
        Collection first = Collection.Create("First");
        Collection second = Collection.Create("Second");
        _collectionStore.Upsert(first);
        _collectionStore.Upsert(second);

        _highscoreStore.Upsert(account.Id, first.Id, "matching", 12);
        _highscoreStore.Upsert(account.Id, second.Id, "matching", 4);
        _highscoreStore.Upsert(account.Id, first.Id, "matching", 15);

        Assert.That(_highscoreStore.Read(account.Id, first.Id, "matching"), Is.EqualTo(15));
        Assert.That(_highscoreStore.Read(account.Id, second.Id, "matching"), Is.EqualTo(4));

        _collectionStore.Delete(first.Id);
        Assert.That(_highscoreStore.Read(account.Id, first.Id, "matching"), Is.Zero);
        Assert.That(_highscoreStore.Read(account.Id, second.Id, "matching"), Is.EqualTo(4));
    }

    [Test]
    public void HighscoreService_UsesCurrentCollectionForReadsAndWrites()
    {
        Account account = Account.Create("Alice");
        _accountStore.Upsert(account);
        var first = Collection.Create("First");
        var second = Collection.Create("Second");
        _collectionStore.Upsert(first);
        _collectionStore.Upsert(second);
        var accountService = new AccountService(_accountStore, TestAccounts.Context(account.Id));
        var collectionService = new CollectionService(_deckStore, _cardStore, _noteStore, _collectionStore);
        var service = new HighscoreService(_highscoreStore, accountService, collectionService);

        collectionService.SetCurrentCollection(first.Id);
        Assert.That(service.RecordMatchingHighscore(10), Is.EqualTo(10));
        collectionService.SetCurrentCollection(second.Id);
        Assert.That(service.GetMatchingHighscore(), Is.Zero);
        Assert.That(service.RecordMatchingHighscore(3), Is.EqualTo(3));
        collectionService.SetCurrentCollection(first.Id);
        Assert.That(service.GetMatchingHighscore(), Is.EqualTo(10));
    }

    [Test]
    public void AccountStore_UpsertReadAndDelete_RoundTripsAllFields()
    {
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(
                new DateOnly(2026, 12, 20),
                6,
                [new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)]),
            42,
            275,
            3,
            ["WhiteCat", "Midnight"],
            "Midnight");

        _accountStore.Upsert(account);

        Account? loaded = _accountStore.Read(account.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.Name, Is.EqualTo("Alice"));
        Assert.That(loaded.Streak, Is.EqualTo(account.Streak));
        Assert.That(loaded.Coins, Is.EqualTo(42));
        Assert.That(loaded.StreakFreezes, Is.EqualTo(3));
        Assert.That(loaded.Xp, Is.EqualTo(275));
        Assert.That(loaded.OwnedAssets, Is.EqualTo(new[] { "WhiteCat", "Midnight" }));
        Assert.That(loaded.SelectedHelperSkin, Is.EqualTo("Midnight"));
        Assert.That(loaded.SelectedHelperAccessory, Is.Null);
        Assert.That(_accountStore.ReadAll(), Has.Length.EqualTo(2));

        var accountService = new AccountService(_accountStore, TestAccounts.Context(account.Id));
        Assert.That(accountService.GetAccountInfo()!.Xp, Is.EqualTo(275));

        account.AddCoins(8);
        account.AddXp(180);
        account.SetStreak(account.Streak.CheckOff(new DateOnly(2026, 12, 26)));
        _accountStore.Upsert(account);

        loaded = _accountStore.Read(account.Id);
        Assert.That(loaded!.Coins, Is.EqualTo(50));
        Assert.That(loaded.Xp, Is.EqualTo(455));
        Assert.That(
            loaded.Streak,
            Is.EqualTo(new Streak(
                new DateOnly(2026, 12, 20),
                7,
                [new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)])));
        Assert.That(_accountStore.ReadAll(), Has.Length.EqualTo(2));

        _accountStore.Delete(account.Id);
        Assert.That(_accountStore.Read(account.Id), Is.Null);
        Assert.That(_accountStore.ReadAll().Select(item => item.Id), Is.EqualTo(new[] { _account.Id }));

        using var conn = new SqliteConnection($"Data Source={_dbPath}");
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA table_info(Accounts);";
        var columns = new List<string>();
        using var reader = pragma.ExecuteReader();
        while (reader.Read())
        {
            columns.Add(reader.GetString(1));
        }
        Assert.That(columns, Does.Contain("Xp"));
        Assert.That(columns, Does.Not.Contain("Level"));
        Assert.That(columns, Does.Not.Contain("Tier"));
    }

    [Test]
    public void CardAndNoteStores_RoundTripNotes()
    {
        var note = new Note(Guid.NewGuid(), "Front", "Back", notes: "Additional note");
        _noteStore.Upsert(note);
        var card = new Card(
            Guid.NewGuid(),
            note.Id,
            Progress.Create(),
            DateTimeOffset.UtcNow,
            note.Frontside,
            note.Backside,
            notes: note.Notes);
        _cardStore.Upsert(card);

        Assert.That(_noteStore.Read(note.Id)!.Notes, Is.EqualTo("Additional note"));
        Assert.That(_cardStore.Read(card.Id)!.Notes, Is.EqualTo("Additional note"));
    }

    [Test]
    public void NoteService_UpdateAndDelete_PersistAcrossSqliteStores()
    {
        var note = new Note(Guid.NewGuid(), "Old front", "Old back", NoteType.BothDirections, "Old notes");
        _noteStore.Upsert(note);
        Card first = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2),
            DateTimeOffset.UtcNow.AddDays(1), "Old front", "Old back", 0, 3, "Old notes");
        Card second = new(Guid.NewGuid(), note.Id, Progress.Create(),
            DateTimeOffset.UtcNow, "Old back", "Old front", 1, 1, "Old notes");
        _cardStore.Upsert(first);
        _cardStore.Upsert(second);

        var service = new NoteService(_noteStore, _cardStore);
        service.UpdateNote(first, "New front", "New back", "New notes");

        Assert.That(_cardStore.ReadAllFromNote(note.Id), Has.Count.EqualTo(2));
        Assert.That(_noteStore.Read(note.Id)!.Frontside, Is.EqualTo("New front"));
        Assert.That(_cardStore.Read(first.Id)!.Frontside, Is.EqualTo("New front"));
        Assert.That(_cardStore.Read(first.Id)!.Notes, Is.EqualTo("New notes"));
        Assert.That(_cardStore.Read(first.Id)!.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 2)));
        Assert.That(_cardStore.Read(first.Id)!.Lapses, Is.EqualTo(3));
        Assert.That(_cardStore.Read(second.Id)!.Frontside, Is.EqualTo("New back"));
        Assert.That(_cardStore.Read(second.Id)!.Backside, Is.EqualTo("New front"));

        service.DeleteNote(note.Id);

        Assert.That(_noteStore.Read(note.Id), Is.Null);
        Assert.That(_cardStore.Read(first.Id), Is.Null);
        Assert.That(_cardStore.Read(second.Id), Is.Null);
        Assert.That(_cardStore.ReadAllFromNote(note.Id), Is.Empty);
    }

    [Test]
    public void NoteService_GenerateCards_PassesNotesToCards()
    {
        var stores = new InMemoryStores();
        var service = new NoteService(stores, stores);
        var note = Note.Create("Front", "Back", notes: "Additional note");

        service.GenerateCards(note);

        Assert.That(note.Cards, Has.Count.EqualTo(1));
        Assert.That(note.Cards[0].Notes, Is.EqualTo("Additional note"));
    }

    [Test]
    public void AccountCardStore_KeepsProgressPerAccountWhileSharingContent()
    {
        Account other = Account.Create("Other");
        _accountStore.Upsert(other);
        AccountCardStore otherCardStore = CreateAccountCardStore(TestAccounts.Context(other.Id));
        var due = new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
        var card = new Card(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 4), due,
            "Front", "Back", lapses: 2);

        _cardStore.Upsert(card);

        Card seenByOther = otherCardStore.Read(card.Id)!;
        Assert.That(seenByOther.Frontside, Is.EqualTo("Front"));
        Assert.That(seenByOther.Progress, Is.EqualTo(Progress.Create()));
        Assert.That(seenByOther.Lapses, Is.Zero);
        Assert.That(seenByOther.DueUtc, Is.EqualTo(DateTimeOffset.MinValue));

        otherCardStore.Upsert(seenByOther.WithProgress(new Progress(ProgressState.NEW, 1), due.AddDays(5)));

        Card seenByAccount = _cardStore.Read(card.Id)!;
        Assert.That(seenByAccount.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 4)));
        Assert.That(seenByAccount.DueUtc, Is.EqualTo(due));
        Assert.That(seenByAccount.Lapses, Is.EqualTo(2));
        Assert.That(otherCardStore.Read(card.Id)!.Progress, Is.EqualTo(new Progress(ProgressState.NEW, 1)));
        Assert.That(_cardProgressStore.ReadAll(_account.Id).Select(p => p.CardId), Is.EqualTo(new[] { card.Id }));
        Assert.That(_cardProgressStore.ReadAll(other.Id).Select(p => p.CardId), Is.EqualTo(new[] { card.Id }));
    }

    [Test]
    public void AccountCardStore_ReadAllDueBefore_TreatsCardsNeverStudiedByTheAccountAsDue()
    {
        var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        Card studiedLater = CreateCard(now.AddDays(3));
        Card studiedDue = CreateCard(now.AddDays(-1));
        Card neverStudied = CreateCard(now.AddDays(3));
        _cardStore.Upsert(studiedLater);
        _cardStore.Upsert(studiedDue);
        _cardContentStore.Upsert(neverStudied);

        var due = _cardStore.ReadAllDueBefore(now);

        Assert.That(due.Select(card => card.Id), Is.EquivalentTo(new[] { studiedDue.Id, neverStudied.Id }));
    }

    [Test]
    public void AccountCardStore_Delete_RemovesProgressOfEveryAccount()
    {
        Account other = Account.Create("Other");
        _accountStore.Upsert(other);
        AccountCardStore otherCardStore = CreateAccountCardStore(TestAccounts.Context(other.Id));
        Card card = CreateCard(DateTimeOffset.UtcNow);
        _cardStore.Upsert(card);
        otherCardStore.Upsert(card);

        _cardStore.Delete(card.Id);

        Assert.That(_cardContentStore.Read(card.Id), Is.Null);
        Assert.That(_cardProgressStore.Read(card.Id, _account.Id), Is.Null);
        Assert.That(_cardProgressStore.Read(card.Id, other.Id), Is.Null);
    }

    [Test]
    public void CardStore_Initialize_MovesLegacyCardProgressToExistingAccounts()
    {
        string legacyPath = Path.Combine(Path.GetTempPath(), $"ankilingo-legacy-{Guid.NewGuid():N}.db");
        try
        {
            var legacyAccountStore = new AccountStore(legacyPath);
            legacyAccountStore.Initialize();
            Account account = Account.Create("Alice");
            legacyAccountStore.Upsert(account);
            Guid cardId = Guid.NewGuid();
            using (var conn = new SqliteConnection($"Data Source={legacyPath}"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                                  CREATE TABLE Cards (
                                      Id TEXT PRIMARY KEY,
                                      NoteId TEXT NOT NULL,
                                      Front TEXT NOT NULL,
                                      Back TEXT NOT NULL,
                                      ProgressState INTEGER NOT NULL,
                                      ProgressLevel INTEGER NOT NULL,
                                      DueUtc TEXT NOT NULL,
                                      TemplateIdx INTEGER NOT NULL DEFAULT 0,
                                      Lapses INTEGER NOT NULL DEFAULT 0,
                                      Notes TEXT NOT NULL DEFAULT ''
                                  );
                                  INSERT INTO Cards VALUES ($id, $noteId, 'Front', 'Back', 2, 5,
                                      '2026-12-24T08:00:00.0000000+00:00', 1, 3, 'Note');
                                  """;
                cmd.Parameters.AddWithValue("$id", cardId.ToString());
                cmd.Parameters.AddWithValue("$noteId", Guid.NewGuid().ToString());
                cmd.ExecuteNonQuery();
            }

            var contentStore = new CardStore(legacyPath);
            contentStore.Initialize();
            var progressStore = new CardProgressStore(legacyPath);
            progressStore.Initialize();

            Card content = contentStore.Read(cardId)!;
            Assert.That(content.Frontside, Is.EqualTo("Front"));
            Assert.That(content.TemplateIdx, Is.EqualTo(1));
            Assert.That(content.Notes, Is.EqualTo("Note"));
            Assert.That(progressStore.Read(cardId, account.Id), Is.EqualTo(new CardProgress(
                cardId,
                account.Id,
                new Progress(ProgressState.BACKLOG, 5),
                new DateTimeOffset(2026, 12, 24, 8, 0, 0, TimeSpan.Zero),
                3)));

            using var check = new SqliteConnection($"Data Source={legacyPath}");
            check.Open();
            using var pragma = check.CreateCommand();
            pragma.CommandText = "PRAGMA table_info(Cards);";
            var columns = new List<string>();
            using var reader = pragma.ExecuteReader();
            while (reader.Read())
                columns.Add(reader.GetString(1));
            Assert.That(columns, Is.EqualTo(new[] { "Id", "NoteId", "Front", "Back", "TemplateIdx", "Notes" }));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (string suffix in new[] { "", "-wal", "-shm" })
                File.Delete(legacyPath + suffix);
        }
    }

    private static Card CreateCard(DateTimeOffset dueUtc) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), dueUtc, "Front", "Back");

    private static (Note Note, Card Card) CreateNoteWithCard(DateTimeOffset dueUtc)
    {
        var note = Note.Create("Front", "Back");
        Card card = new(Guid.NewGuid(), note.Id, Progress.Create(), dueUtc, "Front", "Back");
        note.AddCard(card);
        return (note, card);
    }
}

public class ServiceConfigTests
{
    [Test]
    public void BuildServices_ResolvesTheAppFromAnAccountScopeOnly()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"ankilingo-services-{Guid.NewGuid():N}.db");
        try
        {
            using (ServiceProvider services = ServiceConfig.BuildServices(databasePath: dbPath))
            {
                Assert.Throws<InvalidOperationException>(() => services.GetRequiredService<MainViewModel>());

                Account account = services.GetRequiredService<AccountRegistry>().CreateAccount("Alice");
                using AccountScope scope = services.GetRequiredService<IAccountScopeFactory>().CreateScope(account.Id);

                Assert.That(scope.GetRequiredService<MainViewModel>().CurrentAccountName, Is.EqualTo("Alice"));
                Assert.That(scope.GetRequiredService<ICardStore>(), Is.TypeOf<AccountCardStore>());
                Assert.That(scope.GetRequiredService<AccountService>().GetAccount()!.Id, Is.EqualTo(account.Id));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (string suffix in new[] { "", "-wal", "-shm" })
                File.Delete(dbPath + suffix);
        }
    }
}
