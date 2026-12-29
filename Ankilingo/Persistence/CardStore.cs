using System;
using System.Collections.Generic;
using System.Globalization;
using Ankilingo.Models.cards;
using Ankilingo.Models.progress;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Models.backlog;

public sealed class CardStore : ICardStore
{
    private readonly string _connectionString;

    public CardStore(string dbPath)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = true
        };
        _connectionString = builder.ToString();
    }

    public void Initialize()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          PRAGMA journal_mode = WAL;
                          PRAGMA synchronous = NORMAL;
                          PRAGMA busy_timeout = 5000;
                          CREATE TABLE IF NOT EXISTS Cards (
                              Id TEXT PRIMARY KEY,
                              NoteId TEXT NOT NULL,
                              Front TEXT NOT NULL,
                              Back TEXT NOT NULL,
                              ProgressState INTEGER NOT NULL,
                              ProgressLevel INTEGER NOT NULL,
                              DueUtc TEXT NOT NULL,
                              TemplateIdx INTEGER NOT NULL DEFAULT 0,
                              Lapses INTEGER NOT NULL DEFAULT 0,
                              Notes TEXT NOT NULL DEFAULT ''
                          );
                          """;
        cmd.ExecuteNonQuery();
        EnsureColumn(conn, "TemplateIdx", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(conn, "Lapses", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(conn, "Notes", "TEXT NOT NULL DEFAULT ''");
    }

    private static void EnsureColumn(SqliteConnection conn, string columnName, string definition)
    {
        using var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Cards') WHERE name = $name;";
        check.Parameters.AddWithValue("$name", columnName);
        if (Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
        {
            return;
        }

        using var alter = conn.CreateCommand();
        alter.CommandText = $"ALTER TABLE Cards ADD COLUMN {columnName} {definition};";
        alter.ExecuteNonQuery();
    }

    public Card? Read(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, NoteId, Front, Back, ProgressState, ProgressLevel, DueUtc, TemplateIdx, Lapses, Notes
                          FROM Cards
                          WHERE Id = $id;
                          """;
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapCard(reader) : null;
    }

    public IReadOnlyList<Card> ReadAllDueBefore(DateTimeOffset time)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, NoteId, Front, Back, ProgressState, ProgressLevel, DueUtc, TemplateIdx, Lapses, Notes
                          FROM Cards
                          WHERE DueUtc <= $time;
                          """;
        cmd.Parameters.AddWithValue("$time", FormatUtc(time));

        return ReadCards(cmd);
    }

    public IReadOnlyList<Card> ReadAllFromDeck(Guid deckId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT c.Id, c.NoteId, c.Front, c.Back, c.ProgressState, c.ProgressLevel, c.DueUtc, c.TemplateIdx, c.Lapses, c.Notes
                          FROM Cards c
                          INNER JOIN DeckCards dc ON dc.CardId = c.Id
                          WHERE dc.DeckId = $deckId;
                          """;
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());

        return ReadCards(cmd);
    }

    public IReadOnlyList<Card> ReadAllFromNote(Guid noteId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, NoteId, Front, Back, ProgressState, ProgressLevel, DueUtc, TemplateIdx, Lapses, Notes
                          FROM Cards
                          WHERE NoteId = $noteId;
                          """;
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());

        return ReadCards(cmd);
    }

    public void Upsert(Card card)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Cards (Id, NoteId, Front, Back, ProgressState, ProgressLevel, DueUtc, TemplateIdx, Lapses, Notes)
                          VALUES ($id, $noteId, $front, $back, $progressState, $progressLevel, $dueUtc, $templateIdx, $lapses, $notes)
                          ON CONFLICT(Id) DO UPDATE SET
                              NoteId = excluded.NoteId,
                              Front = excluded.Front,
                              Back = excluded.Back,
                              ProgressState = excluded.ProgressState,
                              ProgressLevel = excluded.ProgressLevel,
                              DueUtc = excluded.DueUtc,
                              TemplateIdx = excluded.TemplateIdx,
                              Lapses = excluded.Lapses,
                              Notes = excluded.Notes;
                          """;
        cmd.Parameters.AddWithValue("$id", card.Id.ToString());
        cmd.Parameters.AddWithValue("$noteId", card.NoteId.ToString());
        cmd.Parameters.AddWithValue("$front", card.Frontside);
        cmd.Parameters.AddWithValue("$back", card.Backside);
        cmd.Parameters.AddWithValue("$progressState", (int)card.Progress.State);
        cmd.Parameters.AddWithValue("$progressLevel", card.Progress.ProgressLevel);
        cmd.Parameters.AddWithValue("$dueUtc", FormatUtc(card.DueUtc));
        cmd.Parameters.AddWithValue("$templateIdx", card.TemplateIdx);
        cmd.Parameters.AddWithValue("$lapses", card.Lapses);
        cmd.Parameters.AddWithValue("$notes", card.Notes);

        cmd.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Cards WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    private static List<Card> ReadCards(SqliteCommand cmd)
    {
        var cards = new List<Card>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            cards.Add(MapCard(reader));
        }

        return cards;
    }

    private static Card MapCard(SqliteDataReader reader)
    {
        var cardId = Guid.Parse(reader.GetString(0));
        var noteId = Guid.Parse(reader.GetString(1));
        var front = reader.GetString(2);
        var back = reader.GetString(3);
        var progress = new Progress((ProgressState)reader.GetInt32(4), reader.GetInt32(5));
        var dueUtc = DateTimeOffset.Parse(reader.GetString(6), CultureInfo.InvariantCulture);

        return new Card(
            cardId,
            noteId,
            progress,
            dueUtc,
            front,
            back,
            reader.GetInt32(7),
            reader.GetInt32(8),
            reader.GetString(9));
    }

    private static string FormatUtc(DateTimeOffset time) =>
        time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
}
