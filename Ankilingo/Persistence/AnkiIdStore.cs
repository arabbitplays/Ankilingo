using System;
using System.Collections.Generic;
using Ankilingo.Import;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class AnkiIdStore : IAnkiIdStore
{
    private readonly string _connectionString;

    public AnkiIdStore(string dbPath)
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
                          CREATE TABLE IF NOT EXISTS AnkiIds (
                              AnkiId TEXT PRIMARY KEY,
                              Guid TEXT NOT NULL
                          );
                          """;
        cmd.ExecuteNonQuery();
    }

    public Dictionary<string, Guid> ReadAll()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT AnkiId, Guid FROM AnkiIds;";

        var map = new Dictionary<string, Guid>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            map[reader.GetString(0)] = Guid.Parse(reader.GetString(1));
        }

        return map;
    }

    public void Add(string ankiId, Guid guid)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT OR IGNORE INTO AnkiIds (AnkiId, Guid)
                          VALUES ($ankiId, $guid);
                          """;
        cmd.Parameters.AddWithValue("$ankiId", ankiId);
        cmd.Parameters.AddWithValue("$guid", guid.ToString());
        cmd.ExecuteNonQuery();
    }
}
