using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Ankilingo.Export;
using Ankilingo.Import;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Scheduling;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class ExportTests
{
    private static string Info(int row)
    {
        string line = NoteCsvExporter.InfoLines[row];
        return line.IndexOfAny([',', '"']) < 0 ? line : "\"" + line.Replace("\"", "\"\"") + "\"";
    }

    private static string[] DataLines(string csv) =>
        csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray();

    [Test]
    public void BuildCsv_WritesHeaderAndInfoRows_WhenThereAreNoNotes()
    {
        string csv = NoteCsvExporter.BuildCsv([]);

        Assert.That(csv, Does.StartWith("ID,Template,Front,Back,Notes,Deck,,Info\r\n"));
        Assert.That(DataLines(csv), Has.Length.EqualTo(NoteCsvExporter.InfoLines.Count));
        Assert.That(DataLines(csv)[0], Does.StartWith(",,,,,,,"));
    }

    [Test]
    public void BuildCsv_InfoExplainsIdAndTemplateValues()
    {
        string info = string.Join("\n", NoteCsvExporter.InfoLines);

        Assert.That(info, Does.Contain("ID"));
        Assert.That(info, Does.Contain("Simple"));
        Assert.That(info, Does.Contain("BothDirections"));
    }

    [Test]
    public void BuildCsv_WritesNoteColumnsAndEscapesSpecialCharacters()
    {
        var notes = new[]
        {
            new Note(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                "Hello, world",
                "Say \"hi\"",
                NoteType.BothDirections,
                "line one\nline two"),
            new Note(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                "Front",
                "Back",
                NoteType.Simple,
                string.Empty),
        };

        string csv = NoteCsvExporter.BuildCsv(notes);

        string expectedStart =
            "ID,Template,Front,Back,Notes,Deck,,Info\r\n" +
            "11111111-1111-1111-1111-111111111111,BothDirections,\"Hello, world\",\"Say \"\"hi\"\"\",\"line one\nline two\",,," + Info(0) + "\r\n" +
            "22222222-2222-2222-2222-222222222222,Simple,Front,Back,,,," + Info(1) + "\r\n";
        Assert.That(csv, Does.StartWith(expectedStart));
    }

    [Test]
    public void BuildCsv_WritesDeckNameColumn()
    {
        var note = new Note(
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "Front",
            "Back",
            NoteType.Simple,
            "Notes");
        var deckNames = new Dictionary<Guid, string> { [note.Id] = "Languages, Spanish" };

        string csv = NoteCsvExporter.BuildCsv([note], deckNames);

        Assert.That(DataLines(csv)[0], Is.EqualTo(
            "33333333-3333-3333-3333-333333333333,Simple,Front,Back,Notes,\"Languages, Spanish\",," + Info(0)));
    }

    [Test]
    public void BuildCsv_LeavesInfoEmpty_BelowTheLastInfoLine()
    {
        Note[] notes = Enumerable.Range(0, NoteCsvExporter.InfoLines.Count + 1)
            .Select(i => new Note(Guid.NewGuid(), $"f{i}", $"b{i}"))
            .ToArray();

        string[] lines = DataLines(NoteCsvExporter.BuildCsv(notes));

        Assert.That(lines, Has.Length.EqualTo(notes.Length));
        Assert.That(lines[^1], Does.EndWith(",,"));
    }

    [Test]
    public void BuildCsv_RoundTripsThroughTheReader_IgnoringInfoRows()
    {
        var note = new Note(Guid.NewGuid(), "Front", "Back", NoteType.BothDirections, "Notes");
        var deckNames = new Dictionary<Guid, string> { [note.Id] = "Deck" };

        CsvImportData data = CsvNoteReader.Parse(NoteCsvExporter.BuildCsv([note], deckNames));

        Assert.That(data.Rows, Has.Count.EqualTo(1));
        Assert.That(data.Rows[0].Id, Is.EqualTo(note.Id));
        Assert.That(data.Rows[0].Type, Is.EqualTo(NoteType.BothDirections));
        Assert.That(data.Rows[0].Notes, Is.EqualTo("Notes"));
        Assert.That(data.Rows[0].DeckName, Is.EqualTo("Deck"));
    }

    [Test]
    public void ExportViewModel_ExportsSelectedDeckNotesOnceAndSkipsOtherDecks()
    {
        var stores = new InMemoryStores();
        var noteService = TestServiceConfig.CreateNoteService(stores);

        var selectedDeck = Deck.Create("Languages");
        var otherDeck = Deck.Create("Biology");
        Note shared = Note.Create("Hallo", "Hello", NoteType.Simple, "shared");
        shared.AddCard(shared.GenerateCard(0));
        stores.Notes[shared.Id] = shared;
        stores.Cards[shared.Cards[0].Id] = shared.Cards[0];
        selectedDeck.AddNote(shared);

        Note other = Note.Create("Zelle", "Cell", NoteType.Simple, "other");
        other.AddCard(other.GenerateCard(0));
        stores.Notes[other.Id] = other;
        stores.Cards[other.Cards[0].Id] = other.Cards[0];
        otherDeck.AddNote(other);

        var secondDeck = Deck.Create("Languages\x1fSpanish");
        Note spanish = Note.Create("Hola", "Hello", NoteType.BothDirections, "spanish");
        spanish.AddCard(spanish.GenerateCard(0));
        stores.Notes[spanish.Id] = spanish;
        stores.Cards[spanish.Cards[0].Id] = spanish.Cards[0];
        secondDeck.AddNote(spanish);

        var collection = new Collection();
        collection.AddDeck(selectedDeck);
        collection.AddDeck(otherDeck);
        collection.AddDeck(secondDeck);

        string path = Path.Combine(Path.GetTempPath(), $"ankilingo-export-{Guid.NewGuid():N}.csv");
        try
        {
            var viewModel = new ExportViewModel(collection, noteService);
            viewModel.Decks.Single(deck => deck.Deck.Id == selectedDeck.Id).IsSelected = true;
            viewModel.Decks.Single(deck => deck.Deck.Id == secondDeck.Id).IsSelected = true;
            viewModel.ExportPath = path;

            ((ICommand)viewModel.ExportCommand).Execute(null);

            string csv = File.ReadAllText(path);
            Assert.That(viewModel.HasError, Is.False);
            Assert.That(csv, Does.Contain(shared.Id.ToString()));
            Assert.That(csv, Does.Contain(spanish.Id.ToString()));
            Assert.That(csv, Does.Not.Contain(other.Id.ToString()));
            Assert.That(csv.Split(shared.Id.ToString()).Length - 1, Is.EqualTo(1));
            Assert.That(csv, Does.Contain("Languages"));
            Assert.That(csv, Does.Contain("Languages\x1fSpanish"));
            Assert.That(viewModel.StatusMessage, Does.Contain("2 notes"));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Test]
    public void ExportViewModel_ExportsHeaderOnly_WhenNoDecksAreSelected()
    {
        var stores = new InMemoryStores();
        var noteService = TestServiceConfig.CreateNoteService(stores);
        var deck = Deck.Create("Languages");
        Note note = Note.Create("Hallo", "Hello");
        note.AddCard(note.GenerateCard(0));
        stores.Notes[note.Id] = note;
        stores.Cards[note.Cards[0].Id] = note.Cards[0];
        deck.AddNote(note);
        var collection = new Collection();
        collection.AddDeck(deck);

        string path = Path.Combine(Path.GetTempPath(), $"ankilingo-export-{Guid.NewGuid():N}.csv");
        try
        {
            var viewModel = new ExportViewModel(collection, noteService)
            {
                ExportPath = path
            };

            ((ICommand)viewModel.ExportCommand).Execute(null);

            Assert.That(File.ReadAllText(path), Is.EqualTo(NoteCsvExporter.BuildCsv([])));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Test]
    public void MainViewModel_OpensExportViewAndReturnsToPreviousView()
    {
        var stores = new InMemoryStores();
        var viewModel = new MainViewModel(
            TestServiceConfig.CreateCollectionService(stores),
            new ProgressService(),
            null,
            noteService: TestServiceConfig.CreateNoteService(stores));

        ((ICommand)viewModel.OpenExportCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<ExportViewModel>());

        ((ICommand)((ExportViewModel)viewModel.CurrentViewModel).BackCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.Not.TypeOf<ExportViewModel>());
    }

    [Test]
    public void MainViewModel_ClosesExportViewAndShowsCelebration_WhenExportSucceeds()
    {
        var stores = new InMemoryStores();
        var viewModel = new MainViewModel(
            TestServiceConfig.CreateCollectionService(stores),
            new ProgressService(),
            null,
            noteService: TestServiceConfig.CreateNoteService(stores));
        string path = Path.Combine(Path.GetTempPath(), $"ankilingo-export-{Guid.NewGuid():N}.csv");
        try
        {
            ((ICommand)viewModel.OpenExportCommand).Execute(null);
            var export = (ExportViewModel)viewModel.CurrentViewModel;
            export.ExportPath = path;

            ((ICommand)export.ExportCommand).Execute(null);

            Assert.That(viewModel.CurrentViewModel, Is.Not.TypeOf<ExportViewModel>());
            Assert.That(viewModel.Celebration.IsVisible, Is.True);
            Assert.That(viewModel.Celebration.Title, Is.EqualTo("Export complete!"));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}
