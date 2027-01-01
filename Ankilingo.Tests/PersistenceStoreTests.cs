using System.Collections.Generic;
using System.IO;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Highscores;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Quests;
using Ankilingo.Models.Scheduling;
using Ankilingo.Persistence;
using Ankilingo.Services.Accounts;
using Ankilingo.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo.Tests;

public class PersistenceStoreTests
{
    private string _dbPath = null!;
    private SqliteDatabase _database = null!;
    private CollectionStore _collectionStore = null!;
    private CardStore _cardContentStore = null!;
    private CardProgressStore _cardProgressStore = null!;
    private Account _account = null!;
    private AccountContext _accountContext = null!;
    private AccountCardStore _cardStore = null!;
    private NoteStore _noteStore = null!;
    private DeckStore _deckStore = null!;
    private DeckUnlockStore _deckUnlockStore = null!;
    private AccountDeckStore _accountDeckStore = null!;
    private AnkiIdStore _ankiIdStore = null!;
    private AccountStore _accountStore = null!;
    private HelperStore _helperStore = null!;
    private QuestStore _questStore = null!;
    private HighscoreStore _highscoreStore = null!;

    [SetUp]
    public void SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"ankilingo-{Guid.NewGuid():N}.db");
        _database = new SqliteDatabase(_dbPath);
        _database.Initialize();
        _collectionStore = new CollectionStore(_database);
        _cardContentStore = new CardStore(_database);
        _cardProgressStore = new CardProgressStore(_database);
        _noteStore = new NoteStore(_database);
        _deckStore = new DeckStore(_database);
        _ankiIdStore = new AnkiIdStore(_database);
        _accountStore = new AccountStore(_database);
        _helperStore = new HelperStore(_database);
        _questStore = new QuestStore(_database);
        _highscoreStore = new HighscoreStore(_database);

        _collectionStore.Upsert(new Collection());

        // Card reads and writes go through the account-scoped store, as in the app.
        _account = Account.Create("Logged in");
        _accountStore.Upsert(_account);
        _accountContext = TestAccounts.Context(_account.Id);
        _cardStore = CreateAccountCardStore(_accountContext);
        _deckUnlockStore = new DeckUnlockStore(_database);
        _accountDeckStore = CreateAccountDeckStore(_accountContext);
    }

    private AccountDeckStore CreateAccountDeckStore(AccountContext accountContext) =>
        new(_deckStore, _deckUnlockStore, accountContext, _database);

    private AccountCardStore CreateAccountCardStore(AccountContext accountContext) =>
        new(_cardContentStore, _cardProgressStore, accountContext, _database);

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
    public void QuestStore_KeepsWeeksOfEachAccountSeparate()
    {
        var weekStart = new DateOnly(2026, 12, 21);
        Account other = Account.Create("Other");
        _accountStore.Upsert(other);
        Guid questId = Guid.NewGuid();

        _questStore.SaveWeek(_account.Id, weekStart, [new StoredQuestInstance(questId, 3)]);
        _questStore.SaveWeek(other.Id, weekStart, [new StoredQuestInstance(questId, 8, RewardClaimed: true)]);

        Assert.That(_questStore.ReadWeek(_account.Id, weekStart),
            Is.EqualTo(new[] { new StoredQuestInstance(questId, 3) }));
        Assert.That(_questStore.ReadWeek(other.Id, weekStart),
            Is.EqualTo(new[] { new StoredQuestInstance(questId, 8, RewardClaimed: true) }));

        _accountStore.Delete(other.Id);
        Assert.That(_questStore.ReadWeek(other.Id, weekStart), Is.Empty);
        Assert.That(_questStore.ReadWeek(_account.Id, weekStart), Has.Count.EqualTo(1));
    }

    [Test]
    public void QuestStore_SaveAndReadWeek_RoundTripsInstancesAndReplacesWeek()
    {
        var weekStart = new DateOnly(2026, 12, 21);
        var otherWeek = new DateOnly(2026, 12, 28);
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();

        _questStore.SaveWeek(_account.Id, weekStart,
        [
            new StoredQuestInstance(firstId, 3),
            new StoredQuestInstance(secondId, 5, RewardClaimed: true),
        ]);
        _questStore.SaveWeek(_account.Id, otherWeek, [new StoredQuestInstance(firstId, 7)]);

        Assert.That(_questStore.ReadWeek(_account.Id, weekStart), Is.EquivalentTo(new[]
        {
            new StoredQuestInstance(firstId, 3),
            new StoredQuestInstance(secondId, 5, RewardClaimed: true),
        }));
        Assert.That(_questStore.ReadWeek(_account.Id, otherWeek), Is.EquivalentTo(new[]
        {
            new StoredQuestInstance(firstId, 7),
        }));

        _questStore.SaveWeek(_account.Id, weekStart, [new StoredQuestInstance(secondId, 9)]);
        Assert.That(_questStore.ReadWeek(_account.Id, weekStart), Is.EquivalentTo(new[]
        {
            new StoredQuestInstance(secondId, 9),
        }));
    }

    [Test]
    public void CardStore_UpsertAndRead_PreservesNonNullableDueUtc()
    {
        var due = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.FromHours(2));
        var card = new Card(Guid.NewGuid(), StoredNoteId(), new Progress(ProgressState.BACKLOG, 3), due, "Front", "Back");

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
            StoredNoteId(),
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
    public void DeckStore_UpsertAndCardStore_ReadAllFromDeck_RoundTripsNotesAndTheirCards()
    {
        var (note1, card1) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var (note2, card2) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var (note3, card3) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var deck = Deck.Create("Languages");
        var otherDeck = Deck.Create("Biology");
        _deckStore.EnsureDeck(deck);
        _deckStore.EnsureDeck(otherDeck);
        foreach (var note in new[] { note1, note2, note3 })
        {
            StoreNote(note, otherDeck);
            _cardStore.Upsert(note.Cards[0]);
        }

        deck.AddNote(note1);
        deck.AddNote(note2);
        _deckStore.Upsert(deck);

        Assert.That(_deckStore.ReadAll().Select(stored => stored.Name), Is.EquivalentTo(new[] { "Languages", "Biology" }));
        Assert.That(_cardStore.ReadAllFromDeck(deck.Id), Has.Count.EqualTo(2));
        Assert.That(_deckStore.ReadNoteIdsForDeck(deck.Id),
            Is.EquivalentTo(new[] { note1.Id, note2.Id }));

        deck.SetNotes([note2, note3]);
        _deckStore.Upsert(deck);

        // Upsert moves notes in but never unlinks one: note1 stays until it moves or is deleted.
        var cards = _cardStore.ReadAllFromDeck(deck.Id);
        Assert.That(cards.Select(card => card.Id), Is.EquivalentTo(new[] { card1.Id, card2.Id, card3.Id }));
        Assert.That(_deckStore.ReadNoteIdsForDeck(otherDeck.Id), Is.Empty);
    }

    [Test]
    public void DeckStore_MoveNote_ReplacesExistingDeckAssignment()
    {
        var (note, card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var firstDeck = Deck.Create("First");
        var secondDeck = Deck.Create("Second");
        _deckStore.EnsureDeck(firstDeck);
        _deckStore.EnsureDeck(secondDeck);
        StoreNote(note, firstDeck);
        _cardStore.Upsert(card);

        _deckStore.MoveNote(note.Id, secondDeck.Id);

        Assert.That(_deckStore.ReadDeckIdForNote(note.Id), Is.EqualTo(secondDeck.Id));
        Assert.That(_cardStore.ReadAllFromDeck(secondDeck.Id).Select(moved => moved.Id), Is.EqualTo(new[] { card.Id }));
        Assert.That(_deckStore.ReadNoteIdsForDeck(firstDeck.Id), Is.Empty);
        Assert.That(_deckStore.ReadNoteIdsForDeck(secondDeck.Id), Is.EqualTo(new[] { note.Id }));
    }

    [Test]
    public void CardStore_Delete_LeavesEmptyDeckForRemainingNote()
    {
        var (note, card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var deck = Deck.Create("Languages");
        StoreNote(note, deck);
        _cardStore.Upsert(card);

        _cardStore.Delete(card.Id);

        Assert.That(_cardStore.Read(card.Id), Is.Null);
        Assert.That(_cardStore.ReadAllFromDeck(deck.Id), Is.Empty);
        Assert.That(_deckStore.ReadDeckIdForNote(note.Id), Is.EqualTo(deck.Id));
    }

    [Test]
    public void DeckStore_Delete_CascadesToNotesCardsAndProgress()
    {
        var (note, card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var deck = Deck.Create("Languages");
        StoreNote(note, deck);
        _cardStore.Upsert(card);

        _deckStore.Delete(deck.Id);

        Assert.That(_deckStore.ReadAll(), Is.Empty);
        Assert.That(_noteStore.Read(note.Id), Is.Null);
        Assert.That(_cardContentStore.Read(card.Id), Is.Null);
        Assert.That(_cardProgressStore.Read(card.Id, _account.Id), Is.Null);
    }

    [Test]
    public void AnkiIdStore_AddAndReadAll_PreservesMapping()
    {
        _collectionStore.Upsert(new Collection());
        var guid = Guid.NewGuid();
        _ankiIdStore.Add(Collection.DefaultId, "12345", guid);
        _ankiIdStore.Add(Collection.DefaultId, "12345", Guid.NewGuid());

        Dictionary<string, Guid> map = _ankiIdStore.ReadAll(Collection.DefaultId);

        Assert.That(map, Has.Count.EqualTo(1));
        Assert.That(map["12345"], Is.EqualTo(guid));
    }

    [Test]
    public void AnkiIdStore_KeepsMappingsPerCollectionAndDropsThemWithTheCollection()
    {
        Collection first = Collection.Create("First");
        Collection second = Collection.Create("Second");
        _collectionStore.Upsert(first);
        _collectionStore.Upsert(second);
        var firstGuid = Guid.NewGuid();
        var secondGuid = Guid.NewGuid();

        _ankiIdStore.Add(first.Id, "12345", firstGuid);
        _ankiIdStore.Add(second.Id, "12345", secondGuid);

        Assert.That(_ankiIdStore.ReadAll(first.Id)["12345"], Is.EqualTo(firstGuid));
        Assert.That(_ankiIdStore.ReadAll(second.Id)["12345"], Is.EqualTo(secondGuid));

        _collectionStore.Delete(first.Id);

        Assert.That(_ankiIdStore.ReadAll(first.Id), Is.Empty);
        Assert.That(_ankiIdStore.ReadAll(second.Id), Has.Count.EqualTo(1));
    }

    [Test]
    public void AnkiIdMapper_PersistsNewMappingsOnlyOnCommit()
    {
        _collectionStore.Upsert(new Collection());
        var mapper = new AnkiIdMapper(_ankiIdStore);
        Assert.That(mapper.GetGuid("67890"), Is.Null);

        var guid = Guid.NewGuid();
        mapper.Add("67890", guid);
        Assert.That(_ankiIdStore.ReadAll(Collection.DefaultId), Is.Empty);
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
        Assert.That(_ankiIdStore.ReadAll(Collection.DefaultId), Is.Empty);
    }

    [Test]
    public void CollectionService_LoadCollection_LoadsDecksWithNotesAndCards()
    {
        var (note, card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var deck = Deck.Create("Languages");
        StoreNote(note, deck);
        _cardStore.Upsert(card);

        var service = CreateCollectionService();
        var collection = service.LoadCollection();

        Assert.That(collection.Decks, Has.Count.EqualTo(1));
        Assert.That(collection.Decks[0].Name, Is.EqualTo("Languages"));
        Assert.That(collection.Decks[0].Notes, Has.Count.EqualTo(1));
        Assert.That(collection.Decks[0].Notes[0].Id, Is.EqualTo(note.Id));
        Assert.That(collection.Decks[0].Cards, Has.Count.EqualTo(1));
        Assert.That(collection.Decks[0].Cards[0].Id, Is.EqualTo(card.Id));
    }

    [Test]
    public void CollectionService_LoadCollection_AssignsEachDecksCardsToTheirNotesWithProgress()
    {
        var due = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var bothWays = Note.Create("Hola", "Hello", NoteType.BothDirections);
        Card forward = bothWays.GenerateCard(Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 3), due, 0);
        Card reverse = bothWays.GenerateCard(Guid.NewGuid(), Progress.Create(), due, 1);
        var (single, singleCard) = CreateNoteWithCard(due);
        var (otherNote, otherCard) = CreateNoteWithCard(due);
        var spanish = Deck.Create("Spanish");
        var german = Deck.Create("German");
        StoreNote(bothWays, spanish);
        StoreNote(single, spanish);
        StoreNote(otherNote, german);
        _cardStore.Upsert(forward);
        _cardContentStore.Upsert(reverse.Id, reverse.NoteId, reverse.TemplateIdx); // never studied by this account
        _cardStore.Upsert(singleCard);
        _cardStore.Upsert(otherCard);

        Collection collection = CreateCollectionService().LoadCollection();

        Deck loadedSpanish = collection.Decks.Single(deck => deck.Id == spanish.Id);
        Deck loadedGerman = collection.Decks.Single(deck => deck.Id == german.Id);
        Note loadedBothWays = loadedSpanish.Notes.Single(note => note.Id == bothWays.Id);
        Assert.That(loadedBothWays.Cards.Select(card => card.Id), Is.EquivalentTo(new[] { forward.Id, reverse.Id }));
        Assert.That(loadedBothWays.Cards.Single(card => card.Id == forward.Id).Progress,
            Is.EqualTo(new Progress(ProgressState.BACKLOG, 3)));
        Assert.That(loadedBothWays.Cards.Single(card => card.Id == reverse.Id).Progress, Is.EqualTo(Progress.Create()));
        Assert.That(loadedSpanish.Notes.Single(note => note.Id == single.Id).Cards.Select(card => card.Id),
            Is.EqualTo(new[] { singleCard.Id }));
        Assert.That(loadedGerman.Notes.Select(note => note.Id), Is.EqualTo(new[] { otherNote.Id }));
        Assert.That(loadedGerman.Cards.Select(card => card.Id), Is.EqualTo(new[] { otherCard.Id }));
    }

    [Test]
    public void NoteStore_ReadAllFromDeck_ReturnsOnlyThatDecksNotes()
    {
        var (first, _) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var (second, _) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var deck = Deck.Create("Languages");
        StoreNote(first, deck);
        StoreNote(second, Deck.Create("Biology"));

        IReadOnlyList<Note> notes = _noteStore.ReadAllFromDeck(deck.Id);

        Assert.That(notes.Select(note => note.Id), Is.EqualTo(new[] { first.Id }));
        Assert.That(notes[0].Frontside, Is.EqualTo(first.Frontside));
        Assert.That(notes[0].Cards, Is.Empty);
    }

    [Test]
    public void CollectionService_GetDecks_ReturnsCurrentCollectionDecksWithoutContent()
    {
        var (note, card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var deck = Deck.Create("Languages");
        StoreNote(note, deck);
        _cardStore.Upsert(card);
        var otherCollection = Collection.Create("Other");
        _collectionStore.Upsert(otherCollection);
        _deckStore.Upsert(Deck.Create("Biology", otherCollection.Id));

        IReadOnlyList<Deck> decks = CreateCollectionService().GetDecks();

        Assert.That(decks.Select(candidate => candidate.Id), Is.EqualTo(new[] { deck.Id }));
        Assert.That(decks[0].Name, Is.EqualTo("Languages"));
        Assert.That(decks[0].Notes, Is.Empty);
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
    public void CollectionStore_RejectsNamesThatDifferOnlyInCase()
    {
        var collection = Collection.Create("Spanish");
        _collectionStore.Upsert(collection);

        Assert.Throws<SqliteException>(() => _collectionStore.Upsert(Collection.Create("spanish")));

        collection.SetName("SPANISH");
        _collectionStore.Upsert(collection);
        Assert.That(_collectionStore.Read(collection.Id)!.Name, Is.EqualTo("SPANISH"));
    }

    [Test]
    public void DeckStore_RejectsNamesThatDifferOnlyInCaseWithinACollection()
    {
        var other = Collection.Create("Other");
        _collectionStore.Upsert(other);
        _deckStore.EnsureDeck(Deck.Create("Languages", Collection.DefaultId));

        Assert.Throws<SqliteException>(() => _deckStore.EnsureDeck(Deck.Create("languages", Collection.DefaultId)));
        Assert.DoesNotThrow(() => _deckStore.EnsureDeck(Deck.Create("Languages", other.Id)));
    }

    [Test]
    public void DeckService_TryRenameDeck_MovesASubdeckUpOverItsOwnSubdeck()
    {
        string Path(params string[] segments) => string.Join(DeckHierarchy.Separator, segments);
        var deckService = new DeckService(
            _cardStore, _accountDeckStore, new EventMessageQueue(), CreateCollectionService(), _database);
        Deck moved = deckService.CreateDeck(Path("A", "A"), Collection.DefaultId);
        Deck deep = deckService.CreateDeck(Path("A", "A", "A", "X"), Collection.DefaultId);
        Deck shallow = deckService.CreateDeck(Path("A", "A", "X"), Collection.DefaultId);

        // In insertion and in name order, A/A/A/X becomes A/A/X while that deck still holds the name.
        Assert.That(deckService.TryRenameDeck(moved.Id, "A", out string? error), Is.True, error);

        Assert.That(_deckStore.Read(moved.Id)!.Name, Is.EqualTo("A"));
        Assert.That(_deckStore.Read(deep.Id)!.Name, Is.EqualTo(Path("A", "A", "X")));
        Assert.That(_deckStore.Read(shallow.Id)!.Name, Is.EqualTo(Path("A", "X")));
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

        CollectionService service = CreateCollectionService();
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
        var collectionService = CreateCollectionService();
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
    }

    [Test]
    public void CardAndNoteStores_RoundTripNotes()
    {
        var note = new Note(Guid.NewGuid(), "Front", "Back", notes: "Additional note");
        StoreNote(note);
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
        StoreNote(note);
        Card first = new(Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 2),
            DateTimeOffset.UtcNow.AddDays(1), "Old front", "Old back", 0, 3, "Old notes");
        Card second = new(Guid.NewGuid(), note.Id, Progress.Create(),
            DateTimeOffset.UtcNow, "Old back", "Old front", 1, 1, "Old notes");
        _cardStore.Upsert(first);
        _cardStore.Upsert(second);

        var service = new NoteService(
            _noteStore, _cardStore, _accountDeckStore, new EventMessageQueue(), CreateCollectionService(), _database);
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
        var service = TestServiceConfig.CreateNoteService(stores);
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
        var card = new Card(Guid.NewGuid(), StoredNoteId(), new Progress(ProgressState.BACKLOG, 4), due,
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
    public void AccountDeckStore_KeepsUnlockedStatePerAccount()
    {
        Deck deck = Deck.Create("Languages");
        _accountDeckStore.EnsureDeck(deck);
        Account other = Account.Create("Other");
        _accountStore.Upsert(other);
        AccountDeckStore otherDecks = CreateAccountDeckStore(TestAccounts.Context(other.Id));

        _accountDeckStore.SetState(deck.Id, DeckState.UNLOCKED);

        Assert.That(_accountDeckStore.Read(deck.Id)!.State, Is.EqualTo(DeckState.UNLOCKED));
        Assert.That(otherDecks.Read(deck.Id)!.State, Is.EqualTo(DeckState.LOCKED));
        Assert.That(otherDecks.ReadByCollection(deck.CollectionId).Single().State, Is.EqualTo(DeckState.LOCKED));
        Assert.That(_deckStore.Read(deck.Id)!.State, Is.EqualTo(DeckState.LOCKED));

        Deck forOther = otherDecks.Read(deck.Id)!;
        forOther.SetNotes([]);
        otherDecks.Upsert(forOther);
        Assert.That(_accountDeckStore.Read(deck.Id)!.State, Is.EqualTo(DeckState.UNLOCKED));

        _accountDeckStore.SetState(deck.Id, DeckState.LOCKED);
        Assert.That(_accountDeckStore.Read(deck.Id)!.State, Is.EqualTo(DeckState.LOCKED));
    }

    [Test]
    public void StandardSessionStore_RoundTripsSessions_AndDropsEarlierDaysAndDeletedCards()
    {
        var store = new StandardSessionStore(_database);
        var kept = new CardContent(Guid.NewGuid(), StoredNoteId(), "a", "b", 0, "");
        var deleted = new CardContent(Guid.NewGuid(), StoredNoteId(), "c", "d", 0, "");
        _cardContentStore.Upsert(kept.Id, kept.NoteId, kept.TemplateIdx);
        _cardContentStore.Upsert(deleted.Id, deleted.NoteId, deleted.TemplateIdx);
        var today = new DateOnly(2026, 12, 25);
        var yesterday = new StoredStandardSession(
            Collection.DefaultId, today.AddDays(-1), DateTimeOffset.UnixEpoch, 0, 0, 0, false, []);
        var session = new StoredStandardSession(
            Collection.DefaultId,
            today,
            new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero),
            CardsAnswered: 4,
            CompletedCards: 1,
            Lapses: 2,
            Finished: true,
            [
                new StoredStandardSessionCard(deleted.Id, StandardSessionCardKind.Untouched, StandardSessionCardStatus.Learning),
                new StoredStandardSessionCard(kept.Id, StandardSessionCardKind.Review, StandardSessionCardStatus.Completed)
            ]);

        store.Save(_account.Id, yesterday);
        store.Save(_account.Id, session);
        _cardContentStore.Delete(deleted.Id);

        Assert.That(store.Read(_account.Id, Collection.DefaultId, today.AddDays(-1)), Is.Null);
        StoredStandardSession loaded = store.Read(_account.Id, Collection.DefaultId, today)!;
        Assert.That(loaded with { Cards = [] }, Is.EqualTo(session with { Cards = [] }));
        Assert.That(loaded.Cards, Is.EqualTo(new[] { session.Cards[1] }));
        Assert.That(store.Read(Guid.NewGuid(), Collection.DefaultId, today), Is.Null);
    }

    [Test]
    public void CollectionService_RemembersSelectedCollectionPerAccount()
    {
        CollectionService service = CreateCollectionService();
        Collection spanish = service.CreateCollection("Spanish");
        service.SetCurrentCollection(spanish.Id);
        Account other = Account.Create("Other");
        _accountStore.Upsert(other);
        var otherService = new CollectionService(
            _accountDeckStore, _cardStore, _noteStore, _collectionStore, new EventMessageQueue(), _database,
            new SelectedCollectionStore(_database), TestAccounts.Context(other.Id));

        Assert.That(CreateCollectionService().CurrentCollectionId, Is.EqualTo(spanish.Id));
        Assert.That(otherService.CurrentCollectionId, Is.EqualTo(Collection.DefaultId));

        Assert.That(service.TryDeleteCollection(spanish.Id, out _), Is.True);
        Assert.That(CreateCollectionService().CurrentCollectionId, Is.EqualTo(Collection.DefaultId));
    }

    [Test]
    public void CollectionService_TryDeleteCollection_CascadesToNotesCardsAndSessionCards()
    {
        var events = new EventMessageQueue();
        var deleted = new List<DeckDeleted>();
        events.Subscribe<DeckDeleted>(deleted.Add);
        var service = new CollectionService(
            _accountDeckStore, _cardStore, _noteStore, _collectionStore, events, _database,
            new SelectedCollectionStore(_database), _accountContext);
        Collection spanish = service.CreateCollection("Spanish");
        Deck deck = Deck.Create("Verbs", spanish.Id);
        (Note note, Card card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        StoreNote(note, deck);
        _cardStore.Upsert(card);
        (Note kept, Card keptCard) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        StoreNote(kept);
        _cardStore.Upsert(keptCard);
        var sessions = new StandardSessionStore(_database);
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        sessions.Save(_account.Id, new StoredStandardSession(
            spanish.Id, today, DateTimeOffset.UtcNow, 0, 0, 0, false,
            [new StoredStandardSessionCard(card.Id, StandardSessionCardKind.Untouched, StandardSessionCardStatus.Pending)]));

        Assert.That(service.TryDeleteCollection(spanish.Id, out _), Is.True);

        Assert.That(deleted.Select(message => message.DeckId), Is.EqualTo(new[] { deck.Id }));
        Assert.That(deleted[0].Result.RemovedNoteIds, Is.EqualTo(new[] { note.Id }));
        Assert.That(deleted[0].Result.RemovedCardIds, Is.EqualTo(new[] { card.Id }));
        Assert.That(_deckStore.Read(deck.Id), Is.Null);
        Assert.That(_noteStore.Read(note.Id), Is.Null);
        Assert.That(_cardContentStore.Read(card.Id), Is.Null);
        Assert.That(_cardProgressStore.Read(card.Id, _account.Id), Is.Null);
        Assert.That(sessions.Read(_account.Id, spanish.Id, today), Is.Null);
        Assert.That(_noteStore.Read(kept.Id), Is.Not.Null);
        Assert.That(_cardStore.Read(keptCard.Id), Is.Not.Null);
    }

    [Test]
    public void CardProgressStore_ReadMany_ReadsMoreIdsThanOneQueryTakes()
    {
        var studied = new List<Guid>();
        var ids = new List<Guid>();
        _database.Run(() =>
        {
            for (int i = 0; i < SqliteDatabase.MaxIdsPerQuery * 2 + 10; i++)
            {
                Card card = CreateCard(DateTimeOffset.UnixEpoch);
                ids.Add(card.Id);
                if (i % 3 == 0)
                {
                    _cardStore.Upsert(card);
                    studied.Add(card.Id);
                }
            }
        });

        IReadOnlyList<CardProgress> progress = _cardProgressStore.ReadMany(_account.Id, ids);

        Assert.That(progress.Select(entry => entry.CardId), Is.EquivalentTo(studied));
    }

    [Test]
    public void AccountCardStore_ReadMany_ReadsExistingCardsWithTheAccountsProgress()
    {
        var ids = new List<Guid>();
        var studied = new HashSet<Guid>();
        _database.Run(() =>
        {
            for (int i = 0; i < SqliteDatabase.MaxIdsPerQuery + 10; i++)
            {
                Card card = CreateCard(DateTimeOffset.UnixEpoch).WithProgress(new Progress(ProgressState.BACKLOG, 2), DateTimeOffset.UnixEpoch);
                ids.Add(card.Id);
                if (i % 2 == 0)
                {
                    _cardStore.Upsert(card);
                    studied.Add(card.Id);
                }
                else
                {
                    _cardContentStore.Upsert(card.Id, card.NoteId, card.TemplateIdx);
                }
            }
        });
        ids.Add(Guid.NewGuid());

        IReadOnlyList<Card> cards = _cardStore.ReadMany(ids);

        Assert.That(cards.Select(card => card.Id), Is.EquivalentTo(ids.Take(ids.Count - 1)));
        Assert.That(cards.Where(card => card.Progress.State == ProgressState.BACKLOG).Select(card => card.Id),
            Is.EquivalentTo(studied));
    }

    [Test]
    public void DeckStore_Upsert_KeepsNotesOfDeckReadWithoutThem()
    {
        (Note note, Card card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        var deck = Deck.Create("Languages");
        StoreNote(note, deck);
        _cardStore.Upsert(card);
        Deck withoutNotes = _deckStore.ReadByCollection(deck.CollectionId).Single();
        withoutNotes.SetName("Renamed");

        _deckStore.Upsert(withoutNotes);

        Assert.That(_deckStore.Read(deck.Id)!.Name, Is.EqualTo("Renamed"));
        Assert.That(_deckStore.ReadNoteIdsForDeck(deck.Id), Is.EqualTo(new[] { note.Id }));
    }

    [Test]
    public void DeckStore_ReadsSingleDeckById()
    {
        Deck deck = Deck.Create("Languages");
        _deckStore.EnsureDeck(deck);

        Deck? loaded = _deckStore.Read(deck.Id);

        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.Name, Is.EqualTo("Languages"));
        Assert.That(loaded.CollectionId, Is.EqualTo(deck.CollectionId));
        Assert.That(_deckStore.Read(Guid.NewGuid()), Is.Null);
    }

    [Test]
    public void CardStore_RendersContentFromItsNoteWithoutProgress()
    {
        var note = Note.Create("Front", "Back", NoteType.BothDirections, "Notes");
        StoreNote(note);
        var cardId = Guid.NewGuid();

        _cardContentStore.Upsert(cardId, note.Id, CardTemplate.Reverse);

        var expected = new CardContent(cardId, note.Id, "Back", "Front", CardTemplate.Reverse, "Notes");
        Assert.That(_cardContentStore.Read(cardId), Is.EqualTo(expected));
        Assert.That(_cardContentStore.ReadAllFromNote(note.Id), Is.EqualTo(new[] { expected }));
        Assert.That(_cardProgressStore.Read(cardId, _account.Id), Is.Null);
    }

    [Test]
    public void CardStore_ReadsNoteEditsWithoutRewritingTheCard()
    {
        var note = Note.Create("Hola", "Hello", NoteType.BothDirections, "Greeting");
        StoreNote(note);
        Card forward = note.GenerateCard(CardTemplate.Forward);
        Card reverse = note.GenerateCard(CardTemplate.Reverse);
        _cardStore.Upsert(forward);
        _cardStore.Upsert(reverse);

        note.Update("Adiós", "Goodbye", "Farewell");
        _noteStore.Update(note);

        Card loadedForward = _cardStore.Read(forward.Id)!;
        Card loadedReverse = _cardStore.Read(reverse.Id)!;
        Assert.That((loadedForward.Frontside, loadedForward.Backside, loadedForward.Notes),
            Is.EqualTo(("Adiós", "Goodbye", "Farewell")));
        Assert.That((loadedReverse.Frontside, loadedReverse.Backside, loadedReverse.Notes),
            Is.EqualTo(("Goodbye", "Adiós", "Farewell")));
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
    public void ImportCommit_KeepsImportedProgress_ForAccountThatNeverStudiedTheCard()
    {
        Account other = Account.Create("Other");
        _accountStore.Upsert(other);
        AccountCardStore otherCardStore = CreateAccountCardStore(TestAccounts.Context(other.Id));
        var noteId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var firstDue = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var secondDue = new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero);

        // The logged-in account imports the card first, then the other account imports the same card.
        CreateImportCommitter(_cardStore).Commit(new Collection(),
            CreateImportResult(noteId, cardId, new Progress(ProgressState.BACKLOG, 7), firstDue, lapses: 4));
        CreateImportCommitter(otherCardStore).Commit(new Collection(),
            CreateImportResult(noteId, cardId, new Progress(ProgressState.NEW, 3), secondDue, lapses: 1));

        Card seenByOther = otherCardStore.Read(cardId)!;
        Assert.That(seenByOther.Progress, Is.EqualTo(new Progress(ProgressState.NEW, 3)));
        Assert.That(seenByOther.DueUtc, Is.EqualTo(secondDue));
        Assert.That(seenByOther.Lapses, Is.EqualTo(1));

        Card seenByAccount = _cardStore.Read(cardId)!;
        Assert.That(seenByAccount.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 7)));
        Assert.That(seenByAccount.DueUtc, Is.EqualTo(firstDue));
        Assert.That(seenByAccount.Lapses, Is.EqualTo(4));
    }

    [Test]
    public void ImportCommit_KeepsStoredProgress_ForAccountThatStudiedTheCard()
    {
        var noteId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var studiedDue = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

        CreateImportCommitter(_cardStore).Commit(new Collection(),
            CreateImportResult(noteId, cardId, new Progress(ProgressState.BACKLOG, 7), studiedDue, lapses: 4));
        CreateImportCommitter(_cardStore).Commit(new Collection(),
            CreateImportResult(noteId, cardId, new Progress(ProgressState.NEW, 0), studiedDue.AddDays(9), lapses: 0));

        Card seenByAccount = _cardStore.Read(cardId)!;
        Assert.That(seenByAccount.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 7)));
        Assert.That(seenByAccount.DueUtc, Is.EqualTo(studiedDue));
        Assert.That(seenByAccount.Lapses, Is.EqualTo(4));
    }

    private ImportCommitter CreateImportCommitter(ICardStore cardStore) =>
        new(_accountDeckStore, _noteStore, cardStore, new EventMessageQueue(), _database);

    private CollectionService CreateCollectionService() =>
        new(_accountDeckStore, _cardStore, _noteStore, _collectionStore, new EventMessageQueue(), _database,
            new SelectedCollectionStore(_database), _accountContext);

    private static ImportResult CreateImportResult(
        Guid noteId, Guid cardId, Progress progress, DateTimeOffset dueUtc, int lapses)
    {
        // A fresh deck object per import, as the mapper creates one per run.
        var deck = new Deck(Guid.Parse("7f1c3a52-0000-0000-0000-000000000001"), "Imported");
        var note = new Note(noteId, "Front", "Back");
        var card = new Card(cardId, noteId, progress, dueUtc, "Front", "Back", lapses: lapses);
        note.AddCard(card);
        deck.AddNote(note);
        return new ImportResult([deck], [note], [card], 1, 1, 0, 0, 1, 1);
    }

    [Test]
    public void NoteStore_Delete_DeletesTheNotesCardsAndTheirProgress()
    {
        (Note note, Card card) = CreateNoteWithCard(DateTimeOffset.UtcNow);
        StoreNote(note);
        _cardStore.Upsert(card);

        _noteStore.Delete(note.Id);

        Assert.That(_cardContentStore.Read(card.Id), Is.Null);
        Assert.That(_cardProgressStore.Read(card.Id, _account.Id), Is.Null);
    }

    [Test]
    public void ReplaceImport_DeletesDroppedNotesEvenWithoutCards()
    {
        Guid deckId = Guid.Parse("7f1c3a52-0000-0000-0000-000000000001");
        var deck = new Deck(deckId, "Imported");
        var cardless = Note.Create("No", "Cards");
        _accountDeckStore.Upsert(deck);
        StoreNote(cardless, deck);
        Collection collection = CreateCollectionService().LoadCollection();
        Guid noteId = Guid.NewGuid();
        ImportResult result = CreateImportResult(noteId, Guid.NewGuid(), Progress.Create(), DateTimeOffset.UtcNow, 0);
        ImportCommitter committer = CreateImportCommitter(_cardStore);

        ImportDeletionPlan plan = committer.PlanDeletions(collection, result);
        committer.Commit(collection, result, plan);

        Assert.That(plan.NoteIds, Is.EqualTo(new[] { cardless.Id }));
        Assert.That(_noteStore.Read(cardless.Id), Is.Null);
        Assert.That(_deckStore.ReadNoteIdsForDeck(deckId), Is.EqualTo(new[] { noteId }));
    }

    [Test]
    public void UnitOfWork_RollsBackEveryWriteWhenTheWorkFails()
    {
        Note first = Note.Create("First", "Back");
        Note second = Note.Create("Second", "Back");
        Deck deck = Deck.Create("Languages");

        Assert.Throws<InvalidOperationException>(() => _database.Run(() =>
        {
            _deckStore.EnsureDeck(deck);
            _noteStore.Upsert(first, deck.Id);
            _database.Run(() => _noteStore.Upsert(second, deck.Id));
            throw new InvalidOperationException("Fail after writing.");
        }));

        Assert.That(_noteStore.Read(first.Id), Is.Null);
        Assert.That(_noteStore.Read(second.Id), Is.Null);
        Assert.That(_deckStore.Read(deck.Id), Is.Null);
    }

    [Test]
    public void UnitOfWork_CommitsNestedWorkAndSeesItsOwnWrites()
    {
        Note note = Note.Create("Front", "Back");
        Deck deck = Deck.Create("Languages");
        IUnitOfWork unitOfWork = _database;

        Note? readInside = unitOfWork.Run(() =>
        {
            _deckStore.EnsureDeck(deck);
            _noteStore.Upsert(note, deck.Id);
            return _noteStore.Read(note.Id);
        });

        Assert.That(readInside, Is.Not.Null);
        Assert.That(_noteStore.Read(note.Id), Is.Not.Null);
        Assert.That(_deckStore.ReadNoteIdsForDeck(deck.Id), Is.EqualTo(new[] { note.Id }));
    }

    /// <summary>Stores a note for cards that only need one to exist, since cards require their note.</summary>
    private Guid StoredNoteId()
    {
        Note note = Note.Create("Front", "Back");
        StoreNote(note);
        return note.Id;
    }

    private Deck? _notesDeck;

    /// <summary>Stores the note in the given deck, creating the deck if needed; without one, in a shared "Notes" deck.</summary>
    private void StoreNote(Note note, Deck? deck = null)
    {
        deck ??= _notesDeck ??= Deck.Create("Notes");
        _deckStore.EnsureDeck(deck);
        _noteStore.Upsert(note, deck.Id);
    }

    private Card CreateCard(DateTimeOffset dueUtc) =>
        new(Guid.NewGuid(), StoredNoteId(), Progress.Create(), dueUtc, "Front", "Back");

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
