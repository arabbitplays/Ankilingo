using System;
using System.Collections.Generic;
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
                              DueUtc TEXT NULL
                          );
                          """;
        cmd.ExecuteNonQuery();
    }

    public Card? Read(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, NoteId, Front, Back, ProgressState, ProgressLevel, DueUtc
                          FROM Cards
                          WHERE Id = $id;
                          """;
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var cardId = Guid.Parse(reader.GetString(0));
        var noteId = Guid.Parse(reader.GetString(1));
        var front = reader.GetString(2);
        var back = reader.GetString(3);
        var progressState = (ProgressState)reader.GetInt32(4);
        var progressLevel = reader.GetInt32(5);
        DateTimeOffset? dueUtc = reader.IsDBNull(6) ? null : DateTimeOffset.Parse(reader.GetString(6));

        return new Card(cardId, noteId, new Progress(progressState, progressLevel), dueUtc, front, back);
    }

    public IReadOnlyList<Card> ReadAll(DateTimeOffset time)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, NoteId, Front, Back, ProgressState, ProgressLevel, DueUtc
                          FROM Cards
                          WHERE DueUtc IS NULL OR DueUtc <= $time;
                          """;
        cmd.Parameters.AddWithValue("$time", time.ToString("O"));

        var cards = new List<Card>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var cardId = Guid.Parse(reader.GetString(0));
            var noteId = Guid.Parse(reader.GetString(1));
            var front = reader.GetString(2);
            var back = reader.GetString(3);
            var progressState = (ProgressState)reader.GetInt32(4);
            var progressLevel = reader.GetInt32(5);
            DateTimeOffset? dueUtc = reader.IsDBNull(6) ? null : DateTimeOffset.Parse(reader.GetString(6));

            cards.Add(new Card(cardId, noteId, new Progress(progressState, progressLevel), dueUtc, front, back));
        }

        return cards;
    }

    public void Upsert(Card card)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Cards (Id, NoteId, Front, Back, ProgressState, ProgressLevel, DueUtc)
                          VALUES ($id, $noteId, $front, $back, $progressState, $progressLevel, $dueUtc)
                          ON CONFLICT(Id) DO UPDATE SET
                              NoteId = excluded.NoteId,
                              Front = excluded.Front,
                              Back = excluded.Back,
                              ProgressState = excluded.ProgressState,
                              ProgressLevel = excluded.ProgressLevel,
                              DueUtc = excluded.DueUtc;
                          """;
        cmd.Parameters.AddWithValue("$id", card.Id.ToString());
        cmd.Parameters.AddWithValue("$noteId", card.NoteId.ToString());
        cmd.Parameters.AddWithValue("$front", card.Frontside);
        cmd.Parameters.AddWithValue("$back", card.Backside);
        cmd.Parameters.AddWithValue("$progressState", (int)card.Progress.State);
        cmd.Parameters.AddWithValue("$progressLevel", card.Progress.ProgressLevel);
        cmd.Parameters.AddWithValue("$dueUtc", card.DueUtc?.ToString("O") ?? (object)DBNull.Value);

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
}
