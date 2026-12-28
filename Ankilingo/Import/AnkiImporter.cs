using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Ankilingo.Models;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Util;
using Microsoft.Data.Sqlite;
using NLog;
using ZstdSharp;

namespace Ankilingo.Import;

static partial class ClozeParser
{
    [GeneratedRegex(@"\{\{c\d+::(.*?)\}\}")]
    private static partial Regex ClozeRegex();

    public static string StripCloze(string input) =>
        ClozeRegex().Replace(input, "$1");
}

public class AnkiImporter
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private static readonly string TmpZipName = "import.zip";
    
    private static readonly string ExpectedAnkiDbName = "collection.anki21b";
    private static readonly string TmpAnkiDbName = "import.db";

    private readonly IReadOnlyList<string> SupportedModels = ["Einfach", "Lückentext"];

    private readonly ProgressService _progressService;
    private readonly AnkiIdMapper _idMapper;
    private readonly IDeckStore _deckStore;
    private readonly INoteStore _noteStore;
    private readonly ICardStore _cardStore;

    public AnkiImporter(
        ProgressService progressService,
        AnkiIdMapper idMapper,
        IDeckStore deckStore,
        INoteStore noteStore,
        ICardStore cardStore)
    {
        _progressService = progressService;
        _idMapper = idMapper;
        _deckStore = deckStore;
        _noteStore = noteStore;
        _cardStore = cardStore;
    }

    public void CommitToCollection(Collection mainCollection, ImportResult importResult)
    {
        string fileSummary = Summarize(importResult);
        Logger.Info("Committing Anki import: {0}", fileSummary);
        try
        {
            foreach (Note note in importResult.noteMap.Values)
            {
                _noteStore.Upsert(note);
            }

            foreach (Deck importedDeck in importResult.deckMap.Values)
            {
                var mergedCards = new List<Card>(importedDeck.Cards.Count);
                foreach (Card importedCard in importedDeck.Cards)
                {
                    Card? existingCard = _cardStore.Read(importedCard.Id);
                    Card card = existingCard is null
                        ? importedCard
                        : MergeWithStoredCard(importedCard, existingCard);
                    mergedCards.Add(card);
                    _cardStore.Upsert(card);
                }

                importedDeck.SetCards(mergedCards);

                Deck? existingDeck = mainCollection.Decks.FirstOrDefault(deck => deck.Id == importedDeck.Id);
                Deck targetDeck;
                if (existingDeck is null)
                {
                    mainCollection.AddDeck(importedDeck);
                    targetDeck = importedDeck;
                }
                else
                {
                    existingDeck.SetName(importedDeck.Name);
                    existingDeck.SetCards(importedDeck.Cards);
                    targetDeck = existingDeck;
                }

                _deckStore.Upsert(targetDeck);
            }

            _idMapper.Commit();
            Logger.Info("Anki import committed: {0}", fileSummary);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Anki import commit failed: {0}", fileSummary);
            throw;
        }
    }

    public ImportResult Import(string path)
    {
        string fileName = Path.GetFileName(path);
        Logger.Info("Anki import preview started for {0}.", fileName);
        _idMapper.DiscardPending();

        string tmpDir = PathUtil.GetNewTmpFolderPath();
        try
        {
            string dbPath = PrepareFileForImport(tmpDir, path);

            try
            {
                ImportResult result = ReadAnkiDb(dbPath);
                Logger.Info("Anki import preview ready for {0}: {1}", fileName, Summarize(result));
                return result;
            }
            catch (SqliteException ex)
            {
                throw new ImportException($"Could not read the Anki database from '{path}'.", ex);
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Anki import preview failed for {0}.", fileName);
            throw;
        }
        finally
        {
            if (Directory.Exists(tmpDir))
            {
                Directory.Delete(tmpDir, true);
            }
        }
    }

    private static string Summarize(ImportResult result) =>
        $"{result.foundCardCount} cards and {result.foundNoteCount} notes found, " +
        $"{result.addedCardCount} new cards, {result.addedNoteCount} new notes, " +
        $"{result.SkippedCardCount} skipped cards, {result.SkippedNoteCount} skipped notes, " +
        $"{result.deckMap.Count} decks";

    private ImportResult ReadAnkiDb(string dbPath)
    {
        using var conn = new SqliteConnection(BuildConnectionString(dbPath));
        conn.Open();

        Dictionary<string, string> modelMap = ReadModels(conn);
        Dictionary<string, Deck> deckMap = ReadDecks(conn); 
        DateTimeOffset collectionCreatedAt = ReadCollectionCreatedAt(conn);
        var (noteMap, skippedNoteCount, addedNoteCount) = ReadNotes(conn, modelMap);
        var (cardMap, skippedCardCount, addedCardCount) =
            ReadCards(conn, noteMap, deckMap, collectionCreatedAt);

        foreach (var deckId in deckMap
                     .Where(kvp => kvp.Value.GetCardCount() == 0)
                     .Select(kvp => kvp.Key)
                     .ToList())
        {
            deckMap.Remove(deckId);
        }

        return new ImportResult(
            deckMap, noteMap, cardMap,
            noteMap.Count, cardMap.Count, 
            skippedNoteCount, skippedCardCount, 
            addedNoteCount, addedCardCount
        );
    }

    private static DateTimeOffset ReadCollectionCreatedAt(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT crt FROM col LIMIT 1;";
        object? value = cmd.ExecuteScalar();
        if (value is null || value is DBNull)
        {
            throw new ImportException("The Anki collection does not contain a creation timestamp.");
        }

        return DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture));
    }

    private Dictionary<string, string> ReadModels(SqliteConnection conn)
    {
        var modelMap = new Dictionary<string, string>();
        
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT id, name
                          FROM notetypes 
                          """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var name = reader.GetString(1);
            modelMap[id] = name;
        }

        return modelMap;
    }

    private Dictionary<string, Deck> ReadDecks(SqliteConnection conn)
    {
        var deckMap = new Dictionary<string, Deck>();
        
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT id, name
                          FROM decks 
                          """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var name = reader.GetString(1);

            Guid? guid = _idMapper.GetGuid(id);
            if (guid is null)
            {
                guid = Guid.NewGuid();
                _idMapper.Add(id, guid.Value);
            }

            var deck = new Deck(guid.Value, name);
            deckMap[id] = deck;
        }

        return deckMap;
    }

    private (Dictionary<string, Note> noteMap, int skipped, int added) ReadNotes(SqliteConnection conn, Dictionary<string, string> modelMap)
    {
        var noteMap = new Dictionary<string, Note>();
        
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT id, mid, flds
                          FROM notes
                          """;

        int skipped = 0;
        int added = 0;
        
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var modelId = reader.GetString(1);

            if (!modelMap.ContainsKey(modelId) || !SupportedModels.Contains(modelMap[modelId]))
            {
                skipped++;
                continue;
            }
            
            string[] fields = ParseNoteFields(reader.GetString(2), modelMap[modelId]);
            Debug.Assert(fields.Length == 2);

            Guid? guid = _idMapper.GetGuid(id);
            if (guid is null)
            {
                guid = Guid.NewGuid();
                _idMapper.Add(id, guid.Value);
                added++;
            }

            var note = new Note(guid.Value, fields[0], fields[1]);
            noteMap[id] = note;
        }

        return (noteMap, skipped, added);
    }

    private string[] ParseNoteFields(string rawFields, string model)
    {
        string[] fields = rawFields.Split('\x1f', StringSplitOptions.RemoveEmptyEntries);
        
        if (model.Equals("Einfach"))
        {
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = fields[i].Replace("<br>", "\n");
            }
        }
        else if (model.Equals("Lückentext"))
        {
            Debug.Assert(fields.Length == 1);
            string[] lines = fields[0].Split("<br>");
            Debug.Assert(lines.Length >= 2);
            string backside = ClozeParser.StripCloze(lines[1]);
            for (int i = 2; i < lines.Length; i++)
            {
                backside += "\n" + ClozeParser.StripCloze(lines[i]);
            }

            fields = [lines[0], backside];
        }

        return fields;
    }

    private (Dictionary<string, Card> cardMap, int skipped, int added) ReadCards(
        SqliteConnection conn,
        Dictionary<string, Note> noteMap,
        Dictionary<string, Deck> deckMap,
        DateTimeOffset collectionCreatedAt)
    {
        var cardMap = new Dictionary<string, Card>();
        
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT id, nid, did, type, queue, due, ivl, reps, lapses
                          FROM cards 
                          """;

        int skipped = 0;
        int added = 0;
        
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var noteId = reader.GetString(1);
            var deckId = reader.GetString(2);
            var type = reader.GetInt32(3);
            var queue = reader.GetInt32(4);
            var ankiDue = reader.GetInt64(5);
            var interval = reader.GetInt32(6);
            var repetitions = reader.GetInt32(7);
            var lapses = reader.GetInt32(8);
            if (!noteMap.ContainsKey(noteId) || !deckMap.ContainsKey(deckId) || cardMap.ContainsKey(id))
            {
                skipped++;
                continue;
            }

            Progress progress;
            if (type == 0)
            {
                progress = Progress.Create();
            }
            else if (interval == 0)
            {
                progress = new Progress(ProgressState.NEW, 0);
            }
            else
            {
                int level = _progressService.CalculateProgressLevelFromInterval(ProgressState.BACKLOG, TimeSpan.FromDays(interval));
                progress = new Progress(ProgressState.BACKLOG, level);
            }

            DateTimeOffset due = progress.State == ProgressState.UNTOUCHED
                ? _progressService.GetDueUtc(progress)
                : queue == 2
                    ? GetImportedReviewDueUtc(ankiDue, collectionCreatedAt, progress)
                    : _progressService.GetDueUtc(progress);

            Note note = noteMap[noteId];
            
            Guid? guid = _idMapper.GetGuid(id);
            if (guid is null)
            {
                guid = Guid.NewGuid();
                _idMapper.Add(id, guid.Value);
                added++;
            }

            var card = new Card(guid.Value, note.Id, progress, due, note.Frontside, note.Backside);

            Deck deck = deckMap[deckId];
            deck.AddCard(card);

            cardMap[id] = card;
            
        }

        return (cardMap, skipped, added);
    }

    private DateTimeOffset GetImportedReviewDueUtc(
        long ankiDue,
        DateTimeOffset collectionCreatedAt,
        Progress progress)
    {
        // Anki review cards store a scheduler day number relative to the
        // collection's creation date. Map that day to Ankilingo's local 03:00
        // boundary. Other queues use Ankilingo's interval-based due time.
        try
        {
            DateOnly collectionCreatedDate = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTime(collectionCreatedAt, TimeZoneInfo.Local).DateTime);
            DateOnly dueDate = collectionCreatedDate.AddDays(checked((int)ankiDue));
            return LocalDay.GetStartUtc(dueDate, TimeZoneInfo.Local);
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or OverflowException)
        {
            Logger.Warn(ex, "Anki review due day {0} is outside the supported range; using an interval-based due time.", ankiDue);
            return _progressService.GetDueUtc(progress);
        }
    }

    private static Card MergeWithStoredCard(Card importedCard, Card storedCard)
    {
        return new Card(
            importedCard.Id,
            importedCard.NoteId,
            storedCard.Progress,
            storedCard.DueUtc,
            importedCard.Frontside,
            importedCard.Backside);
    }

    private string BuildConnectionString(string dbPath) {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = true
        };
        return builder.ToString();
    }

    private string PrepareFileForImport(string tmpDir, string path)
    {
        string zipPath = Path.Combine(tmpDir, TmpZipName);
        try
        {
            File.Copy(path, zipPath);
            ZipFile.ExtractToDirectory(zipPath, tmpDir, overwriteFiles: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new ImportException($"Could not read the Anki package '{path}'.", ex);
        }

        string dbPath = Path.Combine(tmpDir, ExpectedAnkiDbName);
        string tmpDbPath = Path.Combine(tmpDir, TmpAnkiDbName);
        if (!File.Exists(dbPath))
        {
            throw new ImportException(
                $"No database file named '{ExpectedAnkiDbName}' was found in '{path}'.");
        }

        try
        {
            DecompressZstdFile(dbPath, tmpDbPath);
        }
        catch (Exception ex)
        {
            throw new ImportException($"Could not decompress '{ExpectedAnkiDbName}' from '{path}'.", ex);
        }

        return tmpDbPath;
    }
    
    static void DecompressZstdFile(string sourceZstPath, string destPath)
    {
        byte[] compressed = File.ReadAllBytes(sourceZstPath);
        using var decompressor = new Decompressor();
        byte[] decompressed = decompressor.Unwrap(compressed).ToArray();
        File.WriteAllBytes(destPath, decompressed);
    }
}
