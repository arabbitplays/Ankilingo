using System.Collections.Generic;
using System.IO.Compression;
using Ankilingo.Import;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Tests;

public class AnkiImporterTests
{
    [Test]
    public void Import_ThrowsImportException_WhenAnkiDatabaseIsMissing()
    {
        string packagePath = Path.Combine(Path.GetTempPath(), $"ankilingo-{Guid.NewGuid():N}.apkg");
        try
        {
            using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
            {
                archive.CreateEntry("media");
            }

            var importer = new InMemoryStores().CreateImporter();

            Assert.Throws<ImportException>(() => importer.Import(packagePath));
        }
        finally
        {
            if (File.Exists(packagePath))
            {
                File.Delete(packagePath);
            }
        }
    }

    [Test]
    public void CommitToCollection_AddsNewDecksAndPersistsCardsAndNotes()
    {
        var stores = new InMemoryStores();
        var mainCollection = new Collection();
        var existingDeck = new Deck(Guid.NewGuid(), "Languages");
        stores.Upsert(existingDeck);
        mainCollection.AddDeck(existingDeck);

        var newDeck = Deck.Create("Biology");
        var note = new Note(Guid.NewGuid(), "Cell", "The basic unit of life");
        var card = new Card(
            Guid.NewGuid(),
            note.Id,
            Progress.Create(),
            DateTimeOffset.UtcNow,
            note.Frontside,
            note.Backside);
        note.AddCard(card);
        newDeck.AddNote(note);

        var result = new ImportResult(
            new Dictionary<string, Deck> { ["1"] = newDeck },
            new Dictionary<string, Note> { ["2"] = note },
            new Dictionary<string, Card> { ["3"] = card },
            1, 1, 0, 0, 1, 1);

        var importer = stores.CreateImporter();
        importer.CommitToCollection(mainCollection, result);

        Assert.That(mainCollection.Decks, Has.Count.EqualTo(2));
        Assert.That(stores.Decks, Has.Count.EqualTo(2));
        Assert.That(stores.Notes, Contains.Key(note.Id));
        Assert.That(stores.Cards, Contains.Key(card.Id));
    }

    [Test]
    public void Map_ReadsLapsesFromAnkiCard()
    {
        var stores = new InMemoryStores();
        var mapper = new AnkiImportMapper(new ProgressService(), new AnkiIdMapper(stores));
        var source = new AnkiImportData(
            [new AnkiModel("m1", "Basic", ["Front", "Back"])],
            [new AnkiSourceNote("n1", "m1", ["Front", "Back"])],
            [
                new AnkiSourceCard(
                    "c1", "n1", "d1", Type: 2, Queue: 2, Due: 0, Interval: 10,
                    Repetitions: 3, Lapses: 7, Ord: 0),
            ],
            [new AnkiSourceDeck("d1", "Languages")],
            new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));

        ImportResult result = mapper.Map(source);

        Assert.That(result.Cards, Has.Count.EqualTo(1));
        Assert.That(result.Cards[0].Lapses, Is.EqualTo(7));
    }

    private static AnkiImportData SourceWithDecks(params AnkiSourceDeck[] decks) => new(
        [new AnkiModel("m1", "Basic", ["Front", "Back"])],
        decks.Select((deck, i) => new AnkiSourceNote("n" + i, "m1", ["Front " + i, "Back " + i])).ToArray(),
        decks.Select((deck, i) => new AnkiSourceCard(
            "c" + i, "n" + i, deck.Id, Type: 0, Queue: 0, Due: 0, Interval: 0,
            Repetitions: 0, Lapses: 0, Ord: 0)).ToArray(),
        decks,
        new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));

    [Test]
    public void Map_ImportsIntoAnExistingDeckOfTheSameNameIgnoringCase()
    {
        var stores = new InMemoryStores();
        var idMapper = new AnkiIdMapper(stores);
        var mapper = new AnkiImportMapper(new ProgressService(), idMapper);
        var existing = Deck.Create("Spanish", Collection.DefaultId);

        ImportResult result = mapper.Map(
            SourceWithDecks(new AnkiSourceDeck("d1", "spanish")), Collection.DefaultId, [existing]);

        Assert.That(result.Decks.Select(deck => (deck.Id, deck.Name)),
            Is.EqualTo(new[] { (existing.Id, "Spanish") }));
        Assert.That(idMapper.GetGuid("d1"), Is.EqualTo(existing.Id));
    }

    [Test]
    public void Map_GivesADeckMappedByAnkiIdANewIdWhenAnotherImportedDeckClaimedItByName()
    {
        var stores = new InMemoryStores();
        var idMapper = new AnkiIdMapper(stores);
        var mapper = new AnkiImportMapper(new ProgressService(), idMapper);
        // An earlier import created the deck from Anki deck d1, which was then renamed to "Biology".
        var existing = Deck.Create("Biology", Collection.DefaultId);
        idMapper.Add("d1", existing.Id);

        ImportResult result = mapper.Map(
            SourceWithDecks(new AnkiSourceDeck("d1", "Languages"), new AnkiSourceDeck("d2", "Biology")),
            Collection.DefaultId,
            [existing]);

        Deck biology = result.Decks.Single(deck => deck.Name == "Biology");
        Deck languages = result.Decks.Single(deck => deck.Name == "Languages");
        Assert.That(biology.Id, Is.EqualTo(existing.Id));
        Assert.That(languages.Id, Is.Not.EqualTo(existing.Id));
    }

    [Test]
    public void CommitToCollection_KeepsStoredProgressForOverwrittenCard()
    {
        var stores = new InMemoryStores();
        var storedProgress = new Progress(ProgressState.BACKLOG, 7);
        var storedDue = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var cardId = Guid.NewGuid();
        var noteId = Guid.NewGuid();
        ((ICardStore)stores).Upsert(new Card(
            cardId, noteId, storedProgress, storedDue, "Old front", "Old back", lapses: 4));

        var deck = Deck.Create("Languages");
        var importedCard = new Card(
            cardId,
            noteId,
            new Progress(ProgressState.NEW, 0),
            new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero),
            "New front",
            "New back",
            lapses: 9);
        var importedNote = new Note(noteId, "New front", "New back");
        importedNote.AddCard(importedCard);
        deck.AddNote(importedNote);

        var result = new ImportResult(
            new Dictionary<string, Deck> { ["1"] = deck },
            new Dictionary<string, Note>(),
            new Dictionary<string, Card> { ["3"] = importedCard },
            0, 1, 0, 0, 0, 0);

        stores.CreateImporter().CommitToCollection(new Collection(), result);

        Card saved = stores.Cards[cardId];
        Assert.That(saved.Progress, Is.EqualTo(storedProgress));
        Assert.That(saved.DueUtc, Is.EqualTo(storedDue));
        Assert.That(saved.Lapses, Is.EqualTo(4));
        Assert.That(saved.Frontside, Is.EqualTo("New front"));
        Assert.That(saved.Backside, Is.EqualTo("New back"));
        Assert.That(deck.Cards[0].Progress, Is.EqualTo(storedProgress));
    }

    [Test]
    public void Map_UsesMappedNotesFieldForNotesAndCardsAndEmptyWhenUnmapped()
    {
        var stores = new InMemoryStores();
        var mapper = new AnkiImportMapper(new ProgressService(), new AnkiIdMapper(stores));
        AnkiModel mappedModel = new("m1", "Basic", ["Front", "Back", "Extra"])
        {
            NotesField = "Extra"
        };
        var source = new AnkiImportData(
            [mappedModel],
            [new AnkiSourceNote("n1", "m1", ["Front", "Back", "Additional info"])],
            [
                new AnkiSourceCard(
                    "c1", "n1", "d1", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 0),
            ],
            [new AnkiSourceDeck("d1", "Languages")],
            new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));

        ImportResult result = mapper.Map(source);

        Assert.That(result.Notes, Has.Count.EqualTo(1));
        Assert.That(result.Notes[0].Notes, Is.EqualTo("Additional info"));
        Assert.That(result.Cards[0].Notes, Is.EqualTo("Additional info"));

        AnkiModel unmappedModel = new("m2", "Basic", ["Front", "Back", "Extra"]);
        var unmappedSource = new AnkiImportData(
            [unmappedModel],
            [new AnkiSourceNote("n2", "m2", ["Front", "Back", "Additional info"])],
            [
                new AnkiSourceCard(
                    "c2", "n2", "d2", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 0),
            ],
            [new AnkiSourceDeck("d2", "Languages")],
            new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));

        ImportResult unmappedResult = mapper.Map(unmappedSource);

        Assert.That(unmappedResult.Notes[0].Notes, Is.Empty);
        Assert.That(unmappedResult.Cards[0].Notes, Is.Empty);
    }

    [Test]
    public void Map_CopiesMappedNotesToGeneratedReverseCard()
    {
        var stores = new InMemoryStores();
        var mapper = new AnkiImportMapper(new ProgressService(), new AnkiIdMapper(stores));
        AnkiModel model = new("m1", "Basic", ["Front", "Back", "Extra"])
        {
            Type = NoteType.BothDirections,
            NotesField = "Extra"
        };
        var source = new AnkiImportData(
            [model],
            [new AnkiSourceNote("n1", "m1", ["Front", "Back", "Additional info"])],
            [
                new AnkiSourceCard(
                    "c1", "n1", "d1", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 0),
            ],
            [new AnkiSourceDeck("d1", "Languages")],
            new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));

        ImportResult result = mapper.Map(source);

        Assert.That(result.Cards, Has.Count.EqualTo(2));
        Assert.That(result.Cards.All(card => card.Notes == "Additional info"), Is.True);
    }

    [Test]
    public void Map_ConsolidatesSiblingCardsIntoForwardCardsDeck()
    {
        var stores = new InMemoryStores();
        var mapper = new AnkiImportMapper(new ProgressService(), new AnkiIdMapper(stores));
        AnkiModel model = new("m1", "Basic", ["Front", "Back"])
        {
            Type = NoteType.BothDirections
        };
        var source = new AnkiImportData(
            [model],
            [new AnkiSourceNote("n1", "m1", ["Front", "Back"])],
            [
                new AnkiSourceCard(
                    "c2", "n1", "d2", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 1),
                new AnkiSourceCard(
                    "c1", "n1", "d1", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 0),
            ],
            [new AnkiSourceDeck("d1", "Languages"), new AnkiSourceDeck("d2", "Biology")],
            new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));

        ImportResult result = mapper.Map(source);

        Assert.That(result.Cards, Has.Count.EqualTo(2));
        Assert.That(result.Decks, Has.Count.EqualTo(1));
        Deck deck = result.Decks[0];
        Assert.That(deck.Name, Is.EqualTo("Languages"));
        Assert.That(deck.Cards.Select(card => card.Id), Is.EquivalentTo(result.Cards.Select(card => card.Id)));
    }

    [Test]
    public void Map_ConsolidatesSiblingCardsIntoMajorityDeck()
    {
        var stores = new InMemoryStores();
        var mapper = new AnkiImportMapper(new ProgressService(), new AnkiIdMapper(stores));
        AnkiModel model = new("m1", "Basic", ["Front", "Back"])
        {
            Type = NoteType.BothDirections
        };
        var source = new AnkiImportData(
            [model],
            [new AnkiSourceNote("n1", "m1", ["Front", "Back"])],
            [
                new AnkiSourceCard(
                    "c1", "n1", "d1", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 1),
                new AnkiSourceCard(
                    "c2", "n1", "d2", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 0),
                new AnkiSourceCard(
                    "c3", "n1", "d2", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 1),
            ],
            [new AnkiSourceDeck("d1", "Minority"), new AnkiSourceDeck("d2", "Majority")],
            new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));

        ImportResult result = mapper.Map(source);

        Assert.That(result.Decks, Has.Count.EqualTo(1));
        Assert.That(result.Decks[0].Name, Is.EqualTo("Majority"));
        Assert.That(result.Decks[0].Cards, Has.Count.EqualTo(3));
        Assert.That(result.Decks[0].Notes, Has.Count.EqualTo(1));
    }

    [Test]
    public void Map_KeepsExistingSiblingDeckWhenForwardCardIsMissing()
    {
        var stores = new InMemoryStores();
        var mapper = new AnkiImportMapper(new ProgressService(), new AnkiIdMapper(stores));
        AnkiModel model = new("m1", "Basic", ["Front", "Back"])
        {
            Type = NoteType.BothDirections
        };
        var source = new AnkiImportData(
            [model],
            [new AnkiSourceNote("n1", "m1", ["Front", "Back"])],
            [
                new AnkiSourceCard(
                    "c2", "n1", "d2", Type: 0, Queue: 0, Due: 0, Interval: 0,
                    Repetitions: 0, Lapses: 0, Ord: 1),
            ],
            [new AnkiSourceDeck("d1", "First"), new AnkiSourceDeck("d2", "Second")],
            new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));

        ImportResult result = mapper.Map(source);

        Assert.That(result.Decks, Has.Count.EqualTo(1));
        Assert.That(result.Decks[0].Name, Is.EqualTo("Second"));
        Assert.That(result.Decks[0].Cards, Has.Count.EqualTo(1));
    }

    [Test]
    public void CommitToCollection_PersistsPendingAnkiIdMappings()
    {
        var stores = new InMemoryStores();
        var mapper = new AnkiIdMapper(stores);
        var importer = TestServiceConfig.CreateImporter(stores, mapper);

        mapper.Add("anki-1", Guid.NewGuid());
        Assert.That(stores.AnkiIds, Is.Empty);

        importer.CommitToCollection(
            new Collection(),
            new ImportResult(
                new Dictionary<string, Deck>(),
                new Dictionary<string, Note>(),
                new Dictionary<string, Card>(),
                0, 0, 0, 0, 0, 0));

        Assert.That(stores.AnkiIds, Has.Count.EqualTo(1));
    }
}
