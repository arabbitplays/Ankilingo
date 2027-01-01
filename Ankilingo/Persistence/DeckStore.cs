using System;
using System.Collections.Generic;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class DeckStore : IDeckStore
{
    private readonly SqliteDatabase _database;

    public DeckStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public Deck? Read(Guid id)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, State, CollectionId FROM Decks WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapDeck(reader) : null;
    }

    public Deck[] ReadAll()
    {
        using SqliteSession conn = _database.Open();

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

    public Deck[] ReadByCollection(Guid collectionId)
    {
        using SqliteSession conn = _database.Open();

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
        using SqliteSession conn = _database.Open();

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
        _database.Run(() =>
        {
            using SqliteSession conn = _database.Open();

            using (var delete = conn.CreateCommand())
            {
                delete.CommandText = "DELETE FROM DeckNotes WHERE NoteId = $noteId;";
                delete.Parameters.AddWithValue("$noteId", noteId.ToString());
                delete.ExecuteNonQuery();
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                                  INSERT INTO DeckNotes (DeckId, NoteId)
                                  VALUES ($deckId, $noteId);
                                  """;
                cmd.Parameters.AddWithValue("$deckId", deckId.ToString());
                cmd.Parameters.AddWithValue("$noteId", noteId.ToString());
                cmd.ExecuteNonQuery();
            }
        });
    }

    public void RemoveNoteFromDeck(Guid deckId, Guid noteId)
    {
        using SqliteSession conn = _database.Open();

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
        using SqliteSession conn = _database.Open();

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
        using SqliteSession conn = _database.Open();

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
        _database.Run(() =>
        {
            using SqliteSession conn = _database.Open();

            using (var cmd = conn.CreateCommand())
            {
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
                cmd.CommandText = "DELETE FROM DeckNotes WHERE DeckId = $deckId;";
                cmd.Parameters.AddWithValue("$deckId", deck.Id.ToString());
                cmd.ExecuteNonQuery();
            }

            foreach (Note note in deck.Notes)
            {
                using var deleteOtherLinks = conn.CreateCommand();
                deleteOtherLinks.CommandText = "DELETE FROM DeckNotes WHERE NoteId = $noteId;";
                deleteOtherLinks.Parameters.AddWithValue("$noteId", note.Id.ToString());
                deleteOtherLinks.ExecuteNonQuery();

                using var insert = conn.CreateCommand();
                insert.CommandText = """
                                     INSERT INTO DeckNotes (DeckId, NoteId)
                                     VALUES ($deckId, $noteId);
                                     """;
                insert.Parameters.AddWithValue("$deckId", deck.Id.ToString());
                insert.Parameters.AddWithValue("$noteId", note.Id.ToString());
                insert.ExecuteNonQuery();
            }
        });
    }

    public void Delete(Guid id)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Decks WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    public void Rename(Guid deckId, string name)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Decks SET Name = $name WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", deckId.ToString());
        cmd.Parameters.AddWithValue("$name", name);
        cmd.ExecuteNonQuery();
    }
}
