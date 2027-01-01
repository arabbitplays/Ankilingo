using System;
using System.Collections.Generic;
using Ankilingo.Models.Helpers;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class HelperStore : IMutedHelperStore
{
    private readonly string _connectionString;

    public HelperStore(string dbPath)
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
                          CREATE TABLE IF NOT EXISTS MutedHelpers (
                              AccountId TEXT NOT NULL,
                              HelperId TEXT NOT NULL,
                              PRIMARY KEY (AccountId, HelperId),
                              FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE
                          );
                          """;
        cmd.ExecuteNonQuery();
    }

    public IReadOnlySet<string> ReadMutedHelpers(Guid accountId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT HelperId FROM MutedHelpers WHERE AccountId = $accountId;";
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());

        var helpers = new HashSet<string>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            helpers.Add(reader.GetString(0));
        }

        return helpers;
    }

    public bool IsMuted(Guid accountId, string helperId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT 1 FROM MutedHelpers
                          WHERE AccountId = $accountId AND HelperId = $helperId
                          LIMIT 1;
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$helperId", helperId);

        return cmd.ExecuteScalar() is not null;
    }

    public void AddMutedHelper(Guid accountId, string helperId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT OR IGNORE INTO MutedHelpers (AccountId, HelperId)
                          VALUES ($accountId, $helperId);
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$helperId", helperId);
        cmd.ExecuteNonQuery();
    }
}
