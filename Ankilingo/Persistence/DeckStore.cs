using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Models.collection;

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
                              Name TEXT NOT NULL,
                              State INTEGER NOT NULL
                          );
                          CREATE TABLE IF NOT EXISTS DeckCards (
                              DeckId TEXT NOT NULL,
                              CardId TEXT NOT NULL,
                              PRIMARY KEY (DeckId, CardId),
                              FOREIGN KEY (DeckId) REFERENCES Decks(Id) ON DELETE CASCADE,
                              FOREIGN KEY (CardId) REFERENCES Cards(Id) ON DELETE CASCADE
                          );
                          """;
        cmd.ExecuteNonQuery();

        using var alter = conn.CreateCommand();
        alter.CommandText = "ALTER TABLE Decks ADD COLUMN State INTEGER NOT NULL DEFAULT 0;";
        try
        {
            alter.ExecuteNonQuery();
        }
        catch (SqliteException)
        {
            // Column already exists.
        }
    }

    public Deck[] ReadAll()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, State FROM Decks;";

        var decks = new List<Deck>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            decks.Add(new Deck(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                (DeckState)reader.GetInt32(2)));
        }

        return decks.ToArray();
    }

    public void EnsureDeck(Deck deck)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Decks (Id, Name, State)
                          VALUES ($id, $name, $state)
                          ON CONFLICT(Id) DO NOTHING;
                          """;
        cmd.Parameters.AddWithValue("$id", deck.Id.ToString());
        cmd.Parameters.AddWithValue("$name", deck.Name);
        cmd.Parameters.AddWithValue("$state", (int)deck.State);
        cmd.ExecuteNonQuery();
    }

    public void AddCardToDeck(Guid deckId, Guid cardId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT OR IGNORE INTO DeckCards (DeckId, CardId)
                          VALUES ($deckId, $cardId);
                          """;
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());
        cmd.Parameters.AddWithValue("$cardId", cardId.ToString());
        cmd.ExecuteNonQuery();
    }

    public void RemoveCardFromDeck(Guid deckId, Guid cardId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          DELETE FROM DeckCards
                          WHERE DeckId = $deckId AND CardId = $cardId;
                          """;
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());
        cmd.Parameters.AddWithValue("$cardId", cardId.ToString());
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<Guid> ReadDeckIdsForCard(Guid cardId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DeckId FROM DeckCards WHERE CardId = $cardId;";
        cmd.Parameters.AddWithValue("$cardId", cardId.ToString());

        var deckIds = new List<Guid>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            deckIds.Add(Guid.Parse(reader.GetString(0)));
        }

        return deckIds;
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
                              INSERT INTO Decks (Id, Name, State)
                              VALUES ($id, $name, $state)
                              ON CONFLICT(Id) DO UPDATE SET
                                  Name = excluded.Name,
                                  State = excluded.State;
                              """;
            cmd.Parameters.AddWithValue("$id", deck.Id.ToString());
            cmd.Parameters.AddWithValue("$name", deck.Name);
            cmd.Parameters.AddWithValue("$state", (int)deck.State);
            cmd.ExecuteNonQuery();
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM DeckCards WHERE DeckId = $deckId;";
            cmd.Parameters.AddWithValue("$deckId", deck.Id.ToString());
            cmd.ExecuteNonQuery();
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                              INSERT OR IGNORE INTO DeckCards (DeckId, CardId)
                              VALUES ($deckId, $cardId);
                              """;
            cmd.Parameters.AddWithValue("$deckId", deck.Id.ToString());
            var cardIdParam = cmd.Parameters.Add("$cardId", SqliteType.Text);
            foreach (var card in deck.Cards)
            {
                cardIdParam.Value = card.Id.ToString();
                cmd.ExecuteNonQuery();
            }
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
