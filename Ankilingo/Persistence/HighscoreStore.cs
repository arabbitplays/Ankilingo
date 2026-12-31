using System;
using Ankilingo.Models.highscores;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class HighscoreStore : IHighscoreStore
{
    private readonly string _connectionString;

    public HighscoreStore(string dbPath)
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
                          CREATE TABLE IF NOT EXISTS Highscores (
                              AccountId TEXT NOT NULL,
                              GameId TEXT NOT NULL,
                              Highscore INTEGER NOT NULL DEFAULT 0,
                              PRIMARY KEY (AccountId, GameId),
                              FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE
                          );
                          """;
        cmd.ExecuteNonQuery();
    }

    public int Read(Guid accountId, string gameId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Highscore
                          FROM Highscores
                          WHERE AccountId = $accountId AND GameId = $gameId;
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$gameId", gameId);

        object? result = cmd.ExecuteScalar();
        return result is null or DBNull ? 0 : Convert.ToInt32(result);
    }

    public void Upsert(Guid accountId, string gameId, int highscore)
    {
        if (string.IsNullOrWhiteSpace(gameId))
            throw new ArgumentException("Game id cannot be empty.", nameof(gameId));
        if (highscore < 0)
            throw new ArgumentOutOfRangeException(nameof(highscore), highscore, "Highscore cannot be negative.");

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Highscores (AccountId, GameId, Highscore)
                          VALUES ($accountId, $gameId, $highscore)
                          ON CONFLICT(AccountId, GameId) DO UPDATE SET
                              Highscore = excluded.Highscore;
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$gameId", gameId);
        cmd.Parameters.AddWithValue("$highscore", highscore);
        cmd.ExecuteNonQuery();
    }
}
