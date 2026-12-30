using System;
using System.Collections.Generic;
using System.IO;
using Ankilingo.Import;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.helper;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Models.quests;
using Ankilingo.Persistence;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Ankilingo.Tests;

public class PersistenceStoreTests
{
    private string _dbPath = null!;
    private CardStore _cardStore = null!;
    private NoteStore _noteStore = null!;
    private DeckStore _deckStore = null!;
    private AnkiIdStore _ankiIdStore = null!;
    private AccountStore _accountStore = null!;
    private HelperStore _helperStore = null!;
    private QuestStore _questStore = null!;

    [SetUp]
    public void SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"ankilingo-{Guid.NewGuid():N}.db");
        _cardStore = new CardStore(_dbPath);
        _noteStore = new NoteStore(_dbPath);
        _deckStore = new DeckStore(_dbPath);
        _ankiIdStore = new AnkiIdStore(_dbPath);
        _accountStore = new AccountStore(_dbPath);
        _helperStore = new HelperStore(_dbPath);
        _questStore = new QuestStore(_dbPath);

        _cardStore.Initialize();
        _noteStore.Initialize();
        _deckStore.Initialize();
        _ankiIdStore.Initialize();
        _accountStore.Initialize();
        _helperStore.Initialize();
        _questStore.Initialize();
    }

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
    public void CardStore_Initialize_AddsLapsesColumnToExistingTable()
    {
        string legacyDbPath = Path.Combine(Path.GetTempPath(), $"ankilingo-legacy-{Guid.NewGuid():N}.db");
        try
        {
            using (var conn = new SqliteConnection($"Data Source={legacyDbPath}"))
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
                                      TemplateIdx INTEGER NOT NULL DEFAULT 0
                                  );
                                  """;
                cmd.ExecuteNonQuery();
            }

            var store = new CardStore(legacyDbPath);
            store.Initialize();
            var card = CreateCard(DateTimeOffset.UtcNow).WithLapses(4);
            store.Upsert(card);

            Assert.That(store.Read(card.Id)!.Lapses, Is.EqualTo(4));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (string suffix in new[] { "", "-wal", "-shm" })
            {
                string path = legacyDbPath + suffix;
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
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
    public void DeckStore_UpsertAndCardStore_ReadAllFromDeck_RoundTripDeckCards()
    {
        var card1 = CreateCard(DateTimeOffset.UtcNow);
        var card2 = CreateCard(DateTimeOffset.UtcNow);
        var card3 = CreateCard(DateTimeOffset.UtcNow);
        foreach (var card in new[] { card1, card2, card3 })
        {
            _cardStore.Upsert(card);
        }

        var deck = Deck.Create("Languages");
        deck.AddCard(card1);
        deck.AddCard(card2);
        _deckStore.Upsert(deck);

        Deck[] decks = _deckStore.ReadAll();
        Assert.That(decks, Has.Length.EqualTo(1));
        Assert.That(decks[0].Name, Is.EqualTo("Languages"));
        Assert.That(_cardStore.ReadAllFromDeck(deck.Id), Has.Count.EqualTo(2));

        deck.SetCards([card2, card3]);
        _deckStore.Upsert(deck);

        var cards = _cardStore.ReadAllFromDeck(deck.Id);
        Assert.That(cards.Select(card => card.Id), Is.EquivalentTo(new[] { card2.Id, card3.Id }));
    }

    [Test]
    public void CardStore_Delete_RemovesDeckAssociation()
    {
        var card = CreateCard(DateTimeOffset.UtcNow);
        _cardStore.Upsert(card);

        var deck = Deck.Create("Languages");
        deck.AddCard(card);
        _deckStore.Upsert(deck);

        _cardStore.Delete(card.Id);

        Assert.That(_cardStore.Read(card.Id), Is.Null);
        Assert.That(_cardStore.ReadAllFromDeck(deck.Id), Is.Empty);
    }

    [Test]
    public void DeckStore_Delete_RemovesDeckAndItsAssociations()
    {
        var card = CreateCard(DateTimeOffset.UtcNow);
        _cardStore.Upsert(card);
        var deck = Deck.Create("Languages");
        deck.AddCard(card);
        _deckStore.Upsert(deck);

        _deckStore.Delete(deck.Id);

        Assert.That(_deckStore.ReadAll(), Is.Empty);
        Assert.That(_cardStore.Read(card.Id), Is.Not.Null);
        Assert.That(_cardStore.ReadAllFromDeck(deck.Id), Is.Empty);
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
    public void CollectionService_LoadCollection_LoadsDecksWithCards()
    {
        var card = CreateCard(DateTimeOffset.UtcNow);
        _cardStore.Upsert(card);
        var deck = Deck.Create("Languages");
        deck.AddCard(card);
        _deckStore.Upsert(deck);

        var service = new CollectionService(_deckStore, _cardStore);
        var collection = service.LoadCollection();

        Assert.That(collection.Decks, Has.Count.EqualTo(1));
        Assert.That(collection.Decks[0].Name, Is.EqualTo("Languages"));
        Assert.That(collection.Decks[0].Cards, Has.Count.EqualTo(1));
        Assert.That(collection.Decks[0].Cards[0].Id, Is.EqualTo(card.Id));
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
            3,
            ["WhiteCat", "Midnight"],
            "Midnight",
            xp: 275);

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
        Assert.That(_accountStore.ReadAll(), Has.Length.EqualTo(1));

        var accountService = new AccountService(_accountStore);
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
        Assert.That(_accountStore.ReadAll(), Has.Length.EqualTo(1));

        _accountStore.Delete(account.Id);
        Assert.That(_accountStore.Read(account.Id), Is.Null);
        Assert.That(_accountStore.ReadAll(), Is.Empty);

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

    private static Card CreateCard(DateTimeOffset dueUtc) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), dueUtc, "Front", "Back");
}
