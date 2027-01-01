using System;
using System.Collections.Generic;
using Ankilingo.Models.collection;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Models.collection;

public sealed class CollectionStore : ICollectionStore
{
    private readonly string _connectionString;

    public CollectionStore(string dbPath)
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
                          CREATE TABLE IF NOT EXISTS Collections (
                              Id TEXT PRIMARY KEY,
                              Name TEXT NOT NULL
                          );
                          """;
        cmd.ExecuteNonQuery();
    }

    public Collection? Read(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name FROM Collections WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        return reader.Read()
            ? new Collection(Guid.Parse(reader.GetString(0)), reader.GetString(1))
            : null;
    }

    public Collection[] ReadAll()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name FROM Collections;";

        var collections = new List<Collection>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            collections.Add(new Collection(Guid.Parse(reader.GetString(0)), reader.GetString(1)));
        }

        return collections.ToArray();
    }

    public void Upsert(Collection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Collections (Id, Name)
                          VALUES ($id, $name)
                          ON CONFLICT(Id) DO UPDATE SET
                              Name = excluded.Name;
                          """;
        cmd.Parameters.AddWithValue("$id", collection.Id.ToString());
        cmd.Parameters.AddWithValue("$name", collection.Name);
        cmd.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Collections WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }
}
