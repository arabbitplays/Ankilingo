using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Ankilingo.Models;
using Ankilingo.Models.decks;
using Ankilingo.Util;
using Microsoft.Data.Sqlite;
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
    private static readonly string TmpZipName = "import.zip";
    
    private static readonly string ExpectedAnkiDbName = "collection.anki21b";
    private static readonly string TmpAnkiDbName = "import.db";

    private readonly IReadOnlyList<string> SupportedModels = ["Einfach", "Lückentext"];

    private readonly ProgressService _progressService;

    public AnkiImporter(ProgressService progressService)
    {
        _progressService = progressService;
    }

    public void CommitToCollection(Collection mainCollection, Collection importedCollection)
    {
        ArgumentNullException.ThrowIfNull(mainCollection);
        ArgumentNullException.ThrowIfNull(importedCollection);

        foreach (Deck importedDeck in importedCollection.Decks)
        {
            Deck? targetDeck = mainCollection.Decks.FirstOrDefault(deck => deck.Name == importedDeck.Name);
            if (targetDeck is null)
            {
                mainCollection.AddDeck(importedDeck);
                continue;
            }

            foreach (Card card in importedDeck.Cards)
            {
                bool alreadyImported = targetDeck.Cards.Any(existing =>
                    existing.Frontside == card.Frontside && existing.Backside == card.Backside);
                if (!alreadyImported)
                {
                    targetDeck.AddCard(card);
                }
            }
        }
    }

    public (Collection collection, ImportResult result) Import(Collection mainCollection, string path)
    {
        string tmpDir = PathUtil.GetNewTmpFolderPath();
        try
        {
            string dbPath = PrepareFileForImport(tmpDir, path);

            (Collection collection, ImportResult result) dbReadResult;
            try
            {
                dbReadResult = ReadAnkiDb(dbPath);
            }
            catch (SqliteException ex)
            {
                throw new ImportException($"Could not read the Anki database from '{path}'.", ex);
            }

            return dbReadResult;
        }
        finally
        {
            if (Directory.Exists(tmpDir))
            {
                Directory.Delete(tmpDir, true);
            }
        }
    }

    private (Collection collection, ImportResult result) ReadAnkiDb(string dbPath)
    {
        var collection = new Collection();
        
        using var conn = new SqliteConnection(BuildConnectionString(dbPath));
        conn.Open();

        Dictionary<string, string> modelMap = ReadModels(conn);
        Dictionary<string, Deck> deckMap = ReadDecks(conn); // TODO merge duplicates with the current collection
        var (noteMap, skippedNoteCount) = ReadNotes(conn, modelMap);
        var (cardMap, skippedCardCount) = ReadCards(conn, noteMap, deckMap);

        foreach (Deck deck in deckMap.Values)
        {
            if (deck.GetCardCount() > 0)
            {
                collection.AddDeck(deck);
            }
        }

        return (collection, new ImportResult(noteMap.Count, cardMap.Count, skippedNoteCount, skippedCardCount));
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
            var deck = Deck.Create(name);
            deckMap[id] = deck;
        }

        return deckMap;
    }

    private (Dictionary<string, Note>, int) ReadNotes(SqliteConnection conn, Dictionary<string, string> modelMap)
    {
        var noteMap = new Dictionary<string, Note>();
        
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT id, mid, flds
                          FROM notes
                          """;

        int skipped = 0;
        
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

            var note = new Note(Guid.NewGuid(), fields[0], fields[1]);
            noteMap[id] = note;
        }

        return (noteMap, skipped);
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

    private (Dictionary<string, Card>, int) ReadCards(SqliteConnection conn, Dictionary<string, Note> noteMap, Dictionary<string, Deck> deckMap)
    {
        var cardMap = new Dictionary<string, Card>();
        
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT id, nid, did, type, ivl, reps, lapses 
                          FROM cards 
                          """;

        int skipped = 0;
        
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var noteId = reader.GetString(1);
            var deckId = reader.GetString(2);
            var type = reader.GetInt32(3);
            var interval = reader.GetInt32(4);
            var repetitions = reader.GetInt32(5);
            var lapses = reader.GetInt32(6);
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

            DateTimeOffset due = _progressService.GetDueUtc(progress);

            Note note = noteMap[noteId];
            var card = new Card(Guid.NewGuid(), note.Id, progress, due, note.Frontside, note.Backside);

            Deck deck = deckMap[deckId];
            deck.AddCard(card);

            cardMap[id] = card;
            
        }

        return (cardMap, skipped);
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