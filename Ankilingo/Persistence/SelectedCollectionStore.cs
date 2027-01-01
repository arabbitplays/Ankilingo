using System;
using Ankilingo.Models.Collections;

namespace Ankilingo.Persistence;

public sealed class SelectedCollectionStore : ISelectedCollectionStore
{
    private readonly SqliteDatabase _database;

    public SelectedCollectionStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public Guid? Read(Guid accountId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT CollectionId FROM SelectedCollections WHERE AccountId = $accountId;";
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());

        return cmd.ExecuteScalar() is string collectionId ? Guid.Parse(collectionId) : null;
    }

    public void Save(Guid accountId, Guid collectionId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO SelectedCollections (AccountId, CollectionId)
                          VALUES ($accountId, $collectionId)
                          ON CONFLICT(AccountId) DO UPDATE SET CollectionId = excluded.CollectionId;
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$collectionId", collectionId.ToString());
        cmd.ExecuteNonQuery();
    }
}
