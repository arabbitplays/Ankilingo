using System;
using Ankilingo.Models.Highscores;

namespace Ankilingo.Persistence;

public sealed class HighscoreStore : IHighscoreStore
{
    private readonly SqliteDatabase _database;

    public HighscoreStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public int Read(Guid accountId, Guid collectionId, string gameId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Highscore
                          FROM Highscores
                          WHERE AccountId = $accountId
                            AND CollectionId = $collectionId
                            AND GameId = $gameId;
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$collectionId", collectionId.ToString());
        cmd.Parameters.AddWithValue("$gameId", gameId);

        object? result = cmd.ExecuteScalar();
        return result is null or DBNull ? 0 : Convert.ToInt32(result);
    }

    public void Upsert(Guid accountId, Guid collectionId, string gameId, int highscore)
    {
        if (collectionId == Guid.Empty)
            throw new ArgumentException("Collection id cannot be empty.", nameof(collectionId));
        if (string.IsNullOrWhiteSpace(gameId))
            throw new ArgumentException("Game id cannot be empty.", nameof(gameId));
        if (highscore < 0)
            throw new ArgumentOutOfRangeException(nameof(highscore), highscore, "Highscore cannot be negative.");

        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Highscores (AccountId, CollectionId, GameId, Highscore)
                          VALUES ($accountId, $collectionId, $gameId, $highscore)
                          ON CONFLICT(AccountId, CollectionId, GameId) DO UPDATE SET
                              Highscore = excluded.Highscore;
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$collectionId", collectionId.ToString());
        cmd.Parameters.AddWithValue("$gameId", gameId);
        cmd.Parameters.AddWithValue("$highscore", highscore);
        cmd.ExecuteNonQuery();
    }
}
