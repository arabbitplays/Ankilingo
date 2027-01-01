using System;
using System.Collections.Generic;
using Ankilingo.Models.Decks;

namespace Ankilingo.Persistence;

public sealed class DeckUnlockStore : IDeckUnlockStore
{
    private readonly SqliteDatabase _database;

    public DeckUnlockStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public IReadOnlySet<Guid> ReadUnlockedDeckIds(Guid accountId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DeckId FROM DeckUnlocks WHERE AccountId = $accountId;";
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());

        var deckIds = new HashSet<Guid>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            deckIds.Add(Guid.Parse(reader.GetString(0)));

        return deckIds;
    }

    public void SetUnlocked(Guid accountId, Guid deckId, bool unlocked)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = unlocked
            ? "INSERT OR IGNORE INTO DeckUnlocks (AccountId, DeckId) VALUES ($accountId, $deckId);"
            : "DELETE FROM DeckUnlocks WHERE AccountId = $accountId AND DeckId = $deckId;";
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());
        cmd.ExecuteNonQuery();
    }
}
