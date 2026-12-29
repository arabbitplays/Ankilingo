using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Ankilingo.Util;
using Microsoft.Data.Sqlite;
using NLog;
using ZstdSharp;

namespace Ankilingo.Import;

public sealed class AnkiImportLoader
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private const string TmpZipName = "import.zip";
    private const string ExpectedAnkiDbName = "collection.anki21b";
    private const string TmpAnkiDbName = "import.db";

    public AnkiImportData Load(string path)
    {
        string fileName = Path.GetFileName(path);
        string tmpDir = PathUtil.GetNewTmpFolderPath();
        try
        {
            string dbPath = PrepareFileForImport(tmpDir, path);
            using var conn = new SqliteConnection(BuildConnectionString(dbPath));
            conn.Open();
            // Anki's schema uses a custom collation on several name columns.
            // Register it before SQLite prepares queries against those tables.
            conn.CreateCollation("unicase", (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left, right));
            var models = ReadModels(conn);
            var notes = ReadNotes(conn, models);
            var cards = ReadCards(conn);
            var decks = ReadDecks(conn);
            var result = new AnkiImportData(models, notes, cards, decks, ReadCollectionCreatedAt(conn));
            Logger.Info("Loaded Anki package {0}: {1} models, {2} notes, {3} cards and {4} decks.",
                fileName, models.Count, notes.Count, cards.Count, decks.Count);
            return result;
        }
        catch (SqliteException ex)
        {
            Logger.Error(ex, "Could not load Anki database from {0}.", fileName);
            throw new ImportException($"Could not read the Anki database from '{path}'.", ex);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Anki package load failed for {0}.", fileName);
            throw;
        }
        finally
        {
            if (Directory.Exists(tmpDir))
                Directory.Delete(tmpDir, true);
        }
    }

    private static List<AnkiModel> ReadModels(SqliteConnection conn)
    {
        var models = new Dictionary<string, AnkiModel>();
        using (var cmd = conn.CreateCommand())
        {
            // These are read-all queries; don't depend on Anki's name indexes.
            cmd.CommandText = "SELECT id, name FROM notetypes NOT INDEXED;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                models[reader.GetString(0)] = new AnkiModel(reader.GetString(0), reader.GetString(1), []);
        }

        using var fieldsCmd = conn.CreateCommand();
        fieldsCmd.CommandText = "SELECT ntid, ord, name FROM fields NOT INDEXED ORDER BY ntid, ord;";
        using var fieldsReader = fieldsCmd.ExecuteReader();
        var byModel = new Dictionary<string, List<(int Ord, string Name)>>();
        while (fieldsReader.Read())
        {
            string modelId = fieldsReader.GetString(0);
            if (!byModel.TryGetValue(modelId, out List<(int, string)>? fields))
                byModel[modelId] = fields = [];
            fields.Add((fieldsReader.GetInt32(1), fieldsReader.GetString(2)));
        }

        return models.Values.Select(model => new AnkiModel(
            model.Id,
            model.Name,
            byModel.TryGetValue(model.Id, out var fields)
                ? fields.OrderBy(field => field.Ord).Select(field => field.Name).ToList()
                : [])).ToList();
    }

    private static List<AnkiSourceNote> ReadNotes(SqliteConnection conn, IReadOnlyList<AnkiModel> models)
    {
        var modelIds = models.Select(model => model.Id).ToHashSet();
        var notes = new List<AnkiSourceNote>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, mid, flds FROM notes;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string modelId = reader.GetString(1);
            if (modelIds.Contains(modelId))
                notes.Add(new AnkiSourceNote(reader.GetString(0), modelId, reader.GetString(2).Split('\x1f')));
        }
        return notes;
    }

    private static List<AnkiSourceCard> ReadCards(SqliteConnection conn)
    {
        var cards = new List<AnkiSourceCard>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, nid, did, type, queue, due, ivl, reps, lapses, ord FROM cards;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            cards.Add(new AnkiSourceCard(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetInt32(3), reader.GetInt32(4), reader.GetInt64(5), reader.GetInt32(6),
                reader.GetInt32(7), reader.GetInt32(8), reader.GetInt32(9)));
        return cards;
    }

    private static List<AnkiSourceDeck> ReadDecks(SqliteConnection conn)
    {
        var decks = new List<AnkiSourceDeck>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name FROM decks NOT INDEXED;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            decks.Add(new AnkiSourceDeck(reader.GetString(0), reader.GetString(1)));
        return decks;
    }

    private static DateTimeOffset ReadCollectionCreatedAt(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT crt FROM col LIMIT 1;";
        object? value = cmd.ExecuteScalar();
        if (value is null or DBNull)
            throw new ImportException("The Anki collection does not contain a creation timestamp.");
        return DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture));
    }

    private static string BuildConnectionString(string dbPath) => new SqliteConnectionStringBuilder
    {
        DataSource = dbPath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        ForeignKeys = true,
        // This database lives in a temporary directory that is deleted as soon as
        // loading finishes. Pooled connections can keep its file handle open,
        // preventing cleanup on Windows after the connection is disposed.
        Pooling = false
    }.ToString();

    private static string PrepareFileForImport(string tmpDir, string path)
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
        if (!File.Exists(dbPath))
            throw new ImportException($"No database file named '{ExpectedAnkiDbName}' was found in '{path}'.");

        string tmpDbPath = Path.Combine(tmpDir, TmpAnkiDbName);
        try
        {
            byte[] compressed = File.ReadAllBytes(dbPath);
            using var decompressor = new Decompressor();
            File.WriteAllBytes(tmpDbPath, decompressor.Unwrap(compressed).ToArray());
        }
        catch (Exception ex)
        {
            throw new ImportException($"Could not decompress '{ExpectedAnkiDbName}' from '{path}'.", ex);
        }
        return tmpDbPath;
    }
}
