using System;
using System.IO.Compression;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.decks;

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

            var importer = new AnkiImporter(new ProgressService());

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
    public void CommitToCollection_AddsNewDecksAndSkipsDuplicateCards()
    {
        var mainCollection = new Collection();
        var existingDeck = new Deck("Languages");
        existingDeck.AddCard(CreateCard("Hello", "Hallo"));
        mainCollection.AddDeck(existingDeck);

        var importedCollection = new Collection();
        var importedDeck = new Deck("Languages");
        importedDeck.AddCard(CreateCard("Hello", "Hallo"));
        importedDeck.AddCard(CreateCard("Goodbye", "Auf Wiedersehen"));
        importedCollection.AddDeck(importedDeck);

        var newDeck = new Deck("Biology");
        newDeck.AddCard(CreateCard("Cell", "The basic unit of life"));
        importedCollection.AddDeck(newDeck);

        var importer = new AnkiImporter(new ProgressService());

        importer.CommitToCollection(mainCollection, importedCollection);

        Assert.That(mainCollection.Decks, Has.Count.EqualTo(2));
        Assert.That(mainCollection.Decks[0].GetCardCount(), Is.EqualTo(2));
        Assert.That(mainCollection.Decks[1].Name, Is.EqualTo("Biology"));
    }

    private static Card CreateCard(string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), null, frontside, backside);
    }
}
