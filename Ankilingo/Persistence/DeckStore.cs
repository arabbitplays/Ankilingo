using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Notes;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

/// <summary>Shared deck data. Whether an account unlocked a deck lives in <see cref="DeckUnlockStore" />.</summary>
public sealed class DeckStore : ISharedDeckStore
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
        cmd.CommandText = "SELECT Id, Name, CollectionId FROM Decks WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapDeck(reader) : null;
    }

    public Deck[] ReadAll()
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, CollectionId FROM Decks;";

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
        cmd.CommandText = "SELECT Id, Name, CollectionId FROM Decks WHERE CollectionId = $collectionId;";
        cmd.Parameters.AddWithValue("$collectionId", collectionId.ToString());

        var decks = new List<Deck>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            decks.Add(MapDeck(reader));
        }

        return decks.ToArray();
    }

    private static Deck MapDeck(SqliteDataReader reader)
    {
        return new Deck(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            Guid.Parse(reader.GetString(2)));
    }

    public void EnsureDeck(Deck deck)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Decks (Id, CollectionId, Name)
                          VALUES ($id, $collectionId, $name)
                          ON CONFLICT(Id) DO NOTHING;
                          """;
        cmd.Parameters.AddWithValue("$id", deck.Id.ToString());
        cmd.Parameters.AddWithValue("$collectionId", deck.CollectionId.ToString());
        cmd.Parameters.AddWithValue("$name", deck.Name);
        cmd.ExecuteNonQuery();
    }

    public void MoveNote(Guid noteId, Guid deckId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Notes SET DeckId = $deckId WHERE Id = $noteId;";
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());
        cmd.ExecuteNonQuery();
    }

    public Guid? ReadDeckIdForNote(Guid noteId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DeckId FROM Notes WHERE Id = $noteId;";
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());

        return cmd.ExecuteScalar() is string deckId ? Guid.Parse(deckId) : null;
    }

    public IReadOnlyList<Guid> ReadNoteIdsForDeck(Guid deckId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id FROM Notes WHERE DeckId = $deckId;";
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
        ArgumentNullException.ThrowIfNull(deck);

        _database.Run(() =>
        {
            using SqliteSession conn = _database.Open();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                                  INSERT INTO Decks (Id, CollectionId, Name)
                                  VALUES ($id, $collectionId, $name)
                                  ON CONFLICT(Id) DO UPDATE SET
                                      CollectionId = excluded.CollectionId,
                                      Name = excluded.Name;
                                  """;
                cmd.Parameters.AddWithValue("$id", deck.Id.ToString());
                cmd.Parameters.AddWithValue("$collectionId", deck.CollectionId.ToString());
                cmd.Parameters.AddWithValue("$name", deck.Name);
                cmd.ExecuteNonQuery();
            }

            foreach (Guid[] chunk in deck.NoteIds.Chunk(SqliteDatabase.MaxIdsPerQuery))
            {
                using var move = conn.CreateCommand();
                var parameterNames = new List<string>(chunk.Length);
                foreach (Guid noteId in chunk)
                {
                    string name = "$note" + parameterNames.Count;
                    parameterNames.Add(name);
                    move.Parameters.AddWithValue(name, noteId.ToString());
                }

                move.Parameters.AddWithValue("$deckId", deck.Id.ToString());
                move.CommandText = $"""
                                    UPDATE Notes SET DeckId = $deckId
                                    WHERE Id IN ({string.Join(", ", parameterNames)});
                                    """;
                move.ExecuteNonQuery();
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
