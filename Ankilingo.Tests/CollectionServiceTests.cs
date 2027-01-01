using System.Collections.Generic;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Tests;

public class CollectionServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void GetCollections_CreatesDefaultAndSortsByName()
    {
        var stores = new InMemoryStores();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores);

        Assert.That(service.GetCollections().Select(collection => collection.Name),
            Is.EqualTo(new[] { Collection.DefaultName }));

        service.CreateCollection("spanish");
        service.CreateCollection("Biology");

        Assert.That(service.GetCollections().Select(collection => collection.Name),
            Is.EqualTo(new[] { "Biology", Collection.DefaultName, "spanish" }));
    }

    [Test]
    public void TryCreateCollection_RejectsEmptyAndDuplicateNames()
    {
        var stores = new InMemoryStores();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores);
        service.CreateCollection("Spanish");

        Assert.That(service.TryCreateCollection("  ", out _, out string? emptyError), Is.False);
        Assert.That(emptyError, Is.EqualTo("Collection name cannot be empty."));
        Assert.That(service.TryCreateCollection(" spanish ", out _, out string? duplicateError), Is.False);
        Assert.That(duplicateError, Is.EqualTo("A collection with that name already exists."));
    }

    [Test]
    public void TryRenameCollection_RenamesAndKeepsOwnNameAvailable()
    {
        var stores = new InMemoryStores();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores);
        Collection spanish = service.CreateCollection("Spanish");
        service.CreateCollection("French");

        Assert.That(service.TryRenameCollection(spanish.Id, "SPANISH", out _), Is.True);
        Assert.That(service.GetCollection(spanish.Id)!.Name, Is.EqualTo("SPANISH"));

        Assert.That(service.TryRenameCollection(spanish.Id, "french", out string? error), Is.False);
        Assert.That(error, Is.EqualTo("A collection with that name already exists."));
        Assert.That(service.GetCollection(spanish.Id)!.Name, Is.EqualTo("SPANISH"));
    }

    [Test]
    public void SetCurrentCollection_RaisesChangedOnlyWhenTheCollectionChanges()
    {
        var stores = new InMemoryStores();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores);
        Collection spanish = service.CreateCollection("Spanish");
        var changes = new List<Guid>();
        service.CurrentCollectionChanged += changes.Add;

        service.SetCurrentCollection(spanish.Id);
        service.SetCurrentCollection(spanish.Id);

        Assert.That(changes, Is.EqualTo(new[] { spanish.Id }));
        Assert.That(service.CurrentCollectionId, Is.EqualTo(spanish.Id));
    }

    [Test]
    public void TryDeleteCollection_RemovesDecksNotesAndCardsOfThatCollectionOnly()
    {
        var stores = new InMemoryStores();
        var queue = new EventMessageQueue();
        var deleted = new List<DeckDeleted>();
        queue.Subscribe(message => deleted.Add((DeckDeleted)message), typeof(DeckDeleted));
        CollectionService service = TestServiceConfig.CreateCollectionService(stores, queue);
        Collection spanish = service.CreateCollection("Spanish");
        Card kept = AddDeckWithCard(stores, Collection.DefaultId, "Kept");
        Card removed = AddDeckWithCard(stores, spanish.Id, "Removed");

        Assert.That(service.TryDeleteCollection(spanish.Id, out string? error), Is.True, error);

        Assert.That(stores.Collections, Does.Not.ContainKey(spanish.Id));
        Assert.That(stores.Decks.Values.Select(deck => deck.Name), Is.EqualTo(new[] { "Kept" }));
        Assert.That(stores.Cards.Keys, Is.EqualTo(new[] { kept.Id }));
        Assert.That(stores.Notes.Keys, Is.EqualTo(new[] { kept.NoteId }));
        Assert.That(deleted.Single().Result.RemovedCardIds, Is.EqualTo(new[] { removed.Id }));
    }

    [Test]
    public void TryDeleteCollection_RefusesTheLastCollection()
    {
        var stores = new InMemoryStores();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores);

        Assert.That(service.TryDeleteCollection(service.CurrentCollectionId, out string? error), Is.False);
        Assert.That(error, Is.EqualTo("The last collection cannot be deleted."));
        Assert.That(stores.Collections, Has.Count.EqualTo(1));
    }

    [Test]
    public void TryDeleteCollection_OfTheCurrentCollectionSwitchesOnceItIsDeleted()
    {
        var stores = new InMemoryStores();
        var events = new EventMessageQueue();
        CollectionService service = TestServiceConfig.CreateCollectionService(stores, events);
        Collection spanish = service.CreateCollection("Spanish");
        AddDeckWithCard(stores, spanish.Id, "Verbs");
        service.SetCurrentCollection(spanish.Id);
        var log = new List<string>();
        service.CurrentCollectionChanged += id =>
            log.Add($"switched to {id}, collections: {string.Join(",", service.GetCollections().Select(c => c.Name))}");
        events.Subscribe(_ => log.Add("deck deleted"), [typeof(DeckDeleted)]);

        Assert.That(service.TryDeleteCollection(spanish.Id, out _), Is.True);

        Assert.That(service.CurrentCollectionId, Is.EqualTo(Collection.DefaultId));
        Assert.That(log, Is.EqualTo(new[]
        {
            $"switched to {Collection.DefaultId}, collections: {Collection.DefaultName}",
            "deck deleted"
        }));
    }

    [Test]
    public void SwitchingCollection_StudiesTheNewCollection()
    {
        var clock = new TestTimeProvider(Now);
        var stores = new InMemoryStores();
        CollectionService collectionService = TestServiceConfig.CreateCollectionService(stores);
        Collection empty = collectionService.CreateCollection("Empty");
        AddDeckWithCard(stores, Collection.DefaultId, "Default deck", unlocked: true);
        var progressService = new ProgressService(clock);
        var sessionService = TestServiceConfig.CreateSessionService(
            collectionService, progressService, new CardService(clock, stores), clock, stores);

        Assert.That(sessionService.CreateSessionRunner(), Is.Not.Null);

        collectionService.SetCurrentCollection(empty.Id);

        Assert.That(sessionService.CreateSessionRunner(), Is.Null);
    }

    [Test]
    public void AnkiIdMapper_KeepsMappingsPerCollection()
    {
        var stores = new InMemoryStores();
        var mapper = new AnkiIdMapper(stores);
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();

        mapper.Add("anki-1", first);
        mapper.Commit();
        mapper.UseCollection(second);

        Assert.That(mapper.GetGuid("anki-1"), Is.Null);

        mapper.UseCollection(Collection.DefaultId);
        Assert.That(mapper.GetGuid("anki-1"), Is.EqualTo(first));
    }

    private static Card AddDeckWithCard(InMemoryStores stores, Guid collectionId, string deckName, bool unlocked = false)
    {
        Deck deck = Deck.Create(deckName, collectionId);
        if (unlocked)
            deck.Unlock();
        stores.Upsert(deck);
        var card = new Card(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), Now, deckName + " front", "Back");
        stores.AddCardToDeck(deck, card);
        return card;
    }

    private sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
