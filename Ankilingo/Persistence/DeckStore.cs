using System;
using System.Collections.Generic;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class DeckStore : IDeckStore
{
    private readonly string _connectionString;

    public DeckStore(string dbPath)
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
                          CREATE TABLE IF NOT EXISTS Decks (
                              Id TEXT PRIMARY KEY,
                              CollectionId TEXT NOT NULL,
                              Name TEXT NOT NULL,
                              State INTEGER NOT NULL,
                              FOREIGN KEY (CollectionId) REFERENCES Collections(Id) ON DELETE CASCADE
                          );
                          CREATE TABLE IF NOT EXISTS DeckNotes (
                              DeckId TEXT NOT NULL,
                              NoteId TEXT NOT NULL UNIQUE,
                              PRIMARY KEY (DeckId, NoteId),
                              FOREIGN KEY (DeckId) REFERENCES Decks(Id) ON DELETE CASCADE,
                              FOREIGN KEY (NoteId) REFERENCES Notes(Id) ON DELETE CASCADE
                          );
                          """;
        cmd.ExecuteNonQuery();
    }

    public Deck[] ReadAll()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, State, CollectionId FROM Decks;";

        var decks = new List<Deck>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            decks.Add(MapDeck(reader));
        }

        return decks.ToArray();
    }

    public Deck[] ReadAll(Guid collectionId) => ReadByCollection(collectionId);

    public Deck[] ReadByCollection(Guid collectionId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, State, CollectionId FROM Decks WHERE CollectionId = $collectionId;";
        cmd.Parameters.AddWithValue("$collectionId", collectionId.ToString());

        var decks = new List<Deck>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            decks.Add(MapDeck(reader));
        }

        return decks.ToArray();
    }

    private static Deck MapDeck(SqliteDataReader reader) =>
        new(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            (DeckState)reader.GetInt32(2),
            Guid.Parse(reader.GetString(3)));

    public void EnsureDeck(Deck deck)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Decks (Id, CollectionId, Name, State)
                          VALUES ($id, $collectionId, $name, $state)
                          ON CONFLICT(Id) DO NOTHING;
                          """;
        cmd.Parameters.AddWithValue("$id", deck.Id.ToString());
        cmd.Parameters.AddWithValue("$collectionId", deck.CollectionId.ToString());
        cmd.Parameters.AddWithValue("$name", deck.Name);
        cmd.Parameters.AddWithValue("$state", (int)deck.State);
        cmd.ExecuteNonQuery();
    }

    public void AddNoteToDeck(Guid deckId, Guid noteId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var tx = conn.BeginTransaction();
        using (var delete = conn.CreateCommand())
        {
            delete.Transaction = tx;
            delete.CommandText = "DELETE FROM DeckNotes WHERE NoteId = $noteId;";
            delete.Parameters.AddWithValue("$noteId", noteId.ToString());
            delete.ExecuteNonQuery();
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                              INSERT INTO DeckNotes (DeckId, NoteId)
                              VALUES ($deckId, $noteId);
                              """;
            cmd.Parameters.AddWithValue("$deckId", deckId.ToString());
            cmd.Parameters.AddWithValue("$noteId", noteId.ToString());
            cmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public void RemoveNoteFromDeck(Guid deckId, Guid noteId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          DELETE FROM DeckNotes
                          WHERE DeckId = $deckId AND NoteId = $noteId;
                          """;
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<Guid> ReadDeckIdsForNote(Guid noteId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DeckId FROM DeckNotes WHERE NoteId = $noteId;";
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());

        var deckIds = new List<Guid>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            deckIds.Add(Guid.Parse(reader.GetString(0)));
        }

        return deckIds;
    }

    public IReadOnlyList<Guid> ReadNoteIdsForDeck(Guid deckId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT NoteId FROM DeckNotes WHERE DeckId = $deckId;";
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());

        var noteIds = new List<Guid>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            noteIds.Add(Guid.Parse(reader.GetString(0)));
        }

        return noteIds;
    }

    public void Upsert(Deck deck)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var tx = conn.BeginTransaction();

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                              INSERT INTO Decks (Id, CollectionId, Name, State)
                              VALUES ($id, $collectionId, $name, $state)
                              ON CONFLICT(Id) DO UPDATE SET
                                  CollectionId = excluded.CollectionId,
                                  Name = excluded.Name,
                                  State = excluded.State;
                              """;
            cmd.Parameters.AddWithValue("$id", deck.Id.ToString());
            cmd.Parameters.AddWithValue("$collectionId", deck.CollectionId.ToString());
            cmd.Parameters.AddWithValue("$name", deck.Name);
            cmd.Parameters.AddWithValue("$state", (int)deck.State);
            cmd.ExecuteNonQuery();
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM DeckNotes WHERE DeckId = $deckId;";
            cmd.Parameters.AddWithValue("$deckId", deck.Id.ToString());
            cmd.ExecuteNonQuery();
        }

        foreach (Note note in deck.Notes)
        {
            using var deleteOtherLinks = conn.CreateCommand();
            deleteOtherLinks.Transaction = tx;
            deleteOtherLinks.CommandText = "DELETE FROM DeckNotes WHERE NoteId = $noteId;";
            deleteOtherLinks.Parameters.AddWithValue("$noteId", note.Id.ToString());
            deleteOtherLinks.ExecuteNonQuery();

            using var insert = conn.CreateCommand();
            insert.Transaction = tx;
            insert.CommandText = """
                                 INSERT INTO DeckNotes (DeckId, NoteId)
                                 VALUES ($deckId, $noteId);
                                 """;
            insert.Parameters.AddWithValue("$deckId", deck.Id.ToString());
            insert.Parameters.AddWithValue("$noteId", note.Id.ToString());
            insert.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public void Delete(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Decks WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    public void Rename(Guid deckId, string name)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Decks SET Name = $name WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", deckId.ToString());
        cmd.Parameters.AddWithValue("$name", name);
        cmd.ExecuteNonQuery();
    }
}
