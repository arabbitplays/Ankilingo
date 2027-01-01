using System;
using System.IO;
using System.Linq;
using Ankilingo.Export;
using Ankilingo.Import;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class CsvImportTests
{
    private static readonly DateTimeOffset Due = new(2027, 2, 1, 0, 0, 0, TimeSpan.Zero);

    private InMemoryStores _stores = null!;
    private Collection _collection = null!;
    private CsvImporter _importer = null!;

    private ICardStore CardStore => _stores;
    private INoteStore NoteStore => _stores;

    [SetUp]
    public void SetUp()
    {
        _stores = new InMemoryStores();
        _collection = new Collection();
        _importer = TestServiceConfig.CreateCsvImporter(_stores);
    }

    [Test]
    public void Parse_ReadsExportedCsv_WithEscapedValues()
    {
        var note = new Note(Guid.NewGuid(), "a, \"quoted\"\nfront", "back", NoteType.BothDirections, "line1\r\nline2");
        string csv = NoteCsvExporter.BuildCsv([note], new System.Collections.Generic.Dictionary<Guid, string>
        {
            [note.Id] = "Languages::Spanish"
        });

        CsvNoteRow row = CsvNoteReader.Parse(csv).Rows.Single();

        Assert.That(row.Id, Is.EqualTo(note.Id));
        Assert.That(row.Type, Is.EqualTo(NoteType.BothDirections));
        Assert.That(row.Front, Is.EqualTo(note.Frontside));
        Assert.That(row.Back, Is.EqualTo("back"));
        Assert.That(row.Notes, Is.EqualTo("line1\r\nline2"));
        Assert.That(row.DeckName, Is.EqualTo("Languages::Spanish"));
        Assert.That(row.LineNumber, Is.EqualTo(2));
    }

    [Test]
    public void Parse_MatchesColumnsByName_AndTreatsMissingOptionalColumnsAsNull()
    {
        CsvImportData data = CsvNoteReader.Parse("back,FRONT,extra\nhello,hola,ignored\n\n");

        CsvNoteRow row = data.Rows.Single();
        Assert.That(row.Front, Is.EqualTo("hola"));
        Assert.That(row.Back, Is.EqualTo("hello"));
        Assert.That(row.Id, Is.Null);
        Assert.That(row.Type, Is.Null);
        Assert.That(row.Notes, Is.Null);
        Assert.That(row.DeckName, Is.Null);
    }

    [TestCase("Front\nhola", TestName = "Parse_Throws_WhenBackColumnIsMissing")]
    [TestCase("ID,Front,Back\nnot-a-guid,a,b", TestName = "Parse_Throws_WhenIdIsInvalid")]
    [TestCase("Template,Front,Back\nReverse,a,b", TestName = "Parse_Throws_WhenTemplateIsUnknown")]
    [TestCase("Front,Back\na,b,c", TestName = "Parse_Throws_WhenColumnCountDiffers")]
    [TestCase("Front,Back\n\"a,b", TestName = "Parse_Throws_WhenQuoteIsNotClosed")]
    [TestCase("", TestName = "Parse_Throws_WhenFileIsEmpty")]
    public void Parse_ThrowsImportException(string csv)
    {
        Assert.Throws<ImportException>(() => CsvNoteReader.Parse(csv));
    }

    [Test]
    public void Import_CreatesNewNotes_ForRowsWithoutId()
    {
        ImportResult result = Import("Front,Back,Deck\nhola,hello,Spanish\nadios,bye,\n");

        Assert.That(result.addedNoteCount, Is.EqualTo(2));
        Assert.That(result.addedCardCount, Is.EqualTo(2));
        Assert.That(_stores.Notes.Values.Select(note => note.Frontside), Is.EquivalentTo(new[] { "hola", "adios" }));
        Assert.That(_collection.Decks.Select(deck => deck.Name),
            Is.EquivalentTo(new[] { "Spanish", CsvImportMapper.FallbackDeckName }));
        Assert.That(_stores.Decks.Values.Select(deck => deck.State), Is.All.EqualTo(DeckState.LOCKED));
        Assert.That(_stores.Cards.Values.All(card => card.Progress.State == ProgressState.UNTOUCHED));
    }

    [Test]
    public void Import_CreatesNoteWithGivenId_WhenIdIsNotStored()
    {
        Guid id = Guid.NewGuid();

        ImportResult result = Import($"ID,Front,Back\n{id},hola,hello\n");

        Assert.That(result.addedNoteCount, Is.EqualTo(1));
        Assert.That(_stores.Notes, Contains.Key(id));
    }

    [Test]
    public void Import_UpdatesStoredNote_AndKeepsCardProgressAndOtherNotesOfDeck()
    {
        Deck deck = AddDeck("Spanish");
        (Note note, Card forward, Card reverse) = SeedNote(deck, NoteType.BothDirections);
        (Note untouched, _, _) = SeedNote(deck, NoteType.Simple);

        ImportResult result = Import($"ID,Template,Front,Back,Notes,Deck\n{note.Id},BothDirections,new front,new back,new notes,Spanish\n");

        Assert.That(result.addedNoteCount, Is.Zero);
        Assert.That(result.addedCardCount, Is.Zero);
        Assert.That(NoteStore.Read(note.Id)!.Frontside, Is.EqualTo("new front"));
        Card storedForward = CardStore.Read(forward.Id)!;
        Assert.That(storedForward.Frontside, Is.EqualTo("new front"));
        Assert.That(storedForward.Notes, Is.EqualTo("new notes"));
        Assert.That(storedForward.Progress, Is.EqualTo(forward.Progress));
        Assert.That(storedForward.DueUtc, Is.EqualTo(Due));
        Assert.That(storedForward.Lapses, Is.EqualTo(2));
        Assert.That(CardStore.Read(reverse.Id)!.Frontside, Is.EqualTo("new back"));
        Assert.That(_stores.Cards, Has.Count.EqualTo(3));
        Assert.That(_collection.Decks.Single().NoteIds, Is.EqualTo(new[] { note.Id, untouched.Id }));
        Assert.That(_collection.Decks.Single().Notes[0].Frontside, Is.EqualTo("new front"));
    }

    [Test]
    public void Import_KeepsStoredValues_WhenOptionalColumnsAreMissing()
    {
        Deck deck = AddDeck("Spanish");
        (Note note, _, _) = SeedNote(deck, NoteType.BothDirections);

        Import($"ID,Front,Back\n{note.Id},new front,new back\n");

        Note stored = NoteStore.Read(note.Id)!;
        Assert.That(stored.Type, Is.EqualTo(NoteType.BothDirections));
        Assert.That(stored.Notes, Is.EqualTo("old notes"));
        Assert.That(_collection.Decks.Single().HasNote(note.Id));
    }

    [Test]
    public void Import_DeletesReverseCard_WhenNoteSwitchesToOneDirection()
    {
        Deck deck = AddDeck("Spanish");
        (Note note, Card forward, Card reverse) = SeedNote(deck, NoteType.BothDirections);

        CsvImportData data = CsvNoteReader.Parse($"ID,Template,Front,Back\n{note.Id},Simple,hola,hello\n");
        ImportResult result = _importer.Map(data, _collection);
        ImportDeletionPlan plan = _importer.PlanDeletions(_collection, result);
        _importer.CommitToCollection(_collection, result, plan);

        Assert.That(plan.CardIds, Is.EqualTo(new[] { reverse.Id }));
        Assert.That(plan.NoteIds, Is.Empty);
        Assert.That(_stores.Cards.Keys, Is.EqualTo(new[] { forward.Id }));
        Assert.That(CardStore.Read(forward.Id)!.Progress, Is.EqualTo(forward.Progress));
    }

    [Test]
    public void Import_AddsReverseCard_WhenNoteSwitchesToBothDirections()
    {
        Deck deck = AddDeck("Spanish");
        (Note note, Card forward, _) = SeedNote(deck, NoteType.Simple);

        ImportResult result = Import($"ID,Template,Front,Back\n{note.Id},BothDirections,hola,hello\n");

        Assert.That(result.addedCardCount, Is.EqualTo(1));
        Card added = _stores.Cards.Values.Single(card => card.Id != forward.Id);
        Assert.That(added.TemplateIdx, Is.EqualTo(1));
        Assert.That(added.Progress.State, Is.EqualTo(ProgressState.UNTOUCHED));
        Assert.That(CardStore.Read(forward.Id)!.Progress, Is.EqualTo(forward.Progress));
    }

    [Test]
    public void Import_MovesStoredNote_ToDeckNamedInRow()
    {
        Deck spanish = AddDeck("Spanish");
        Deck french = AddDeck("French");
        (Note note, _, _) = SeedNote(spanish, NoteType.Simple);

        ImportResult result = Import($"ID,Front,Back,Deck\n{note.Id},hola,hello,French\n");

        Assert.That(result.Decks.Single().Id, Is.EqualTo(french.Id));
        Assert.That(spanish.HasNote(note.Id), Is.False);
        Assert.That(french.HasNote(note.Id), Is.True);
        Assert.That(_collection.Decks, Has.Count.EqualTo(2));
    }

    [Test]
    public void Import_ExportedCollection_ChangesNothing()
    {
        Deck deck = AddDeck("Spanish");
        SeedNote(deck, NoteType.BothDirections);
        SeedNote(deck, NoteType.Simple);
        string csv = NoteCsvExporter.BuildCsv(deck.Notes, deck.Notes.ToDictionary(note => note.Id, _ => deck.Name));
        var cardsBefore = _stores.Cards.Values.Select(card => (card.Id, card.Progress, card.DueUtc)).ToArray();

        ImportResult result = Import(csv);

        Assert.That(result.addedNoteCount, Is.Zero);
        Assert.That(result.addedCardCount, Is.Zero);
        Assert.That(_collection.Decks, Has.Count.EqualTo(1));
        Assert.That(_stores.Cards.Values.Select(card => (card.Id, card.Progress, card.DueUtc)),
            Is.EquivalentTo(cardsBefore));
    }

    [Test]
    public void Import_IntoOtherCollection_CopiesNotes_AndLeavesSourceCollectionUntouched()
    {
        Deck source = AddDeck("Spanish");
        (Note note, Card forward, _) = SeedNote(source, NoteType.Simple);
        string csv = NoteCsvExporter.BuildCsv(source.Notes, source.Notes.ToDictionary(n => n.Id, _ => source.Name));
        var target = new Collection(Guid.NewGuid(), "Target");

        ImportResult result = _importer.Map(CsvNoteReader.Parse(csv), target);
        _importer.CommitToCollection(target, result);

        Assert.That(result.addedNoteCount, Is.EqualTo(1));
        Assert.That(source.NoteIds, Is.EqualTo(new[] { note.Id }));
        Assert.That(_stores.ReadDeckIdsForNote(note.Id), Is.EqualTo(new[] { source.Id }));
        Note copy = target.Decks.Single().Notes.Single();
        Assert.That(copy.Id, Is.Not.EqualTo(note.Id));
        Assert.That(copy.Frontside, Is.EqualTo(note.Frontside));
        Assert.That(CardStore.Read(forward.Id)!.Progress, Is.EqualTo(forward.Progress));
        Assert.That(CardStore.ReadAllFromNote(copy.Id).Single().Progress.State, Is.EqualTo(ProgressState.UNTOUCHED));
    }

    [Test]
    public void Map_Throws_WhenIdAppearsTwice()
    {
        Guid id = Guid.NewGuid();
        CsvImportData data = CsvNoteReader.Parse($"ID,Front,Back\n{id},a,b\n{id},c,d\n");

        Assert.Throws<ImportException>(() => _importer.Map(data, _collection));
    }

    [Test]
    public void Map_SkipsRowsWithoutContent()
    {
        ImportResult result = _importer.Map(CsvNoteReader.Parse("Front,Back,Notes\n,,note only\nhola,hello,\n"), _collection);

        Assert.That(result.SkippedNoteCount, Is.EqualTo(1));
        Assert.That(result.Notes, Has.Count.EqualTo(1));
    }

    [Test]
    public void ViewModel_ImportsCsvWithoutMappingStep()
    {
        string path = Path.Combine(Path.GetTempPath(), $"ankilingo-{Guid.NewGuid():N}.csv");
        bool committed = false;
        try
        {
            File.WriteAllText(path, "Front,Back,Deck\nhola,hello,Spanish\n");
            var viewModel = new ImportViewModel(
                _stores.CreateImporter(), _importer, _collection, () => committed = true, () => { });

            viewModel.Import(path);
            Assert.That(viewModel.IsCsvImport, Is.True);
            Assert.That(viewModel.NextCommand.CanExecute(null), Is.True);

            viewModel.NextCommand.Execute(null);
            Assert.That(viewModel.IsSummaryStep, Is.True);
            Assert.That(viewModel.ResultSummary, Does.Contain("Add 1 decks, 1 notes, and 1 cards."));

            viewModel.CommitCommand.Execute(null);
        }
        finally
        {
            File.Delete(path);
        }

        Assert.That(committed, Is.True);
        Assert.That(_collection.Decks.Single().Name, Is.EqualTo("Spanish"));
        Assert.That(_stores.Notes, Has.Count.EqualTo(1));
    }

    private ImportResult Import(string csv)
    {
        ImportResult result = _importer.Map(CsvNoteReader.Parse(csv), _collection);
        _importer.CommitToCollection(_collection, result);
        return result;
    }

    private Deck AddDeck(string name)
    {
        var deck = new Deck(Guid.NewGuid(), name, _collection.Id);
        _collection.AddDeck(deck);
        _stores.Upsert(deck);
        return deck;
    }

    private (Note Note, Card Forward, Card Reverse) SeedNote(Deck deck, NoteType type)
    {
        var note = new Note(Guid.NewGuid(), "hola", "hello", type, "old notes");
        Card forward = note.GenerateCard(Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 3), Due, 0, 2);
        note.AddCard(forward);
        Card reverse = null!;
        if (type == NoteType.BothDirections)
        {
            reverse = note.GenerateCard(Guid.NewGuid(), new Progress(ProgressState.NEW, 1), Due, 1);
            note.AddCard(reverse);
            CardStore.Upsert(reverse);
        }

        CardStore.Upsert(forward);
        NoteStore.Upsert(note);
        deck.AddNote(note);
        _stores.Upsert(deck);
        return (note, forward, reverse);
    }
}
