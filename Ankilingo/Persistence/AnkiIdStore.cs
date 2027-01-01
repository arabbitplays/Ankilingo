using System;
using System.Collections.Generic;
using Ankilingo.Import;

namespace Ankilingo.Persistence;

public sealed class AnkiIdStore : IAnkiIdStore
{
    private readonly SqliteDatabase _database;

    public AnkiIdStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public Dictionary<string, Guid> ReadAll(Guid collectionId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT AnkiId, Guid FROM AnkiIds WHERE CollectionId = $collectionId;";
        cmd.Parameters.AddWithValue("$collectionId", collectionId.ToString());

        var map = new Dictionary<string, Guid>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            map[reader.GetString(0)] = Guid.Parse(reader.GetString(1));
        }

        return map;
    }

    public void Add(Guid collectionId, string ankiId, Guid guid)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT OR IGNORE INTO AnkiIds (CollectionId, AnkiId, Guid)
                          VALUES ($collectionId, $ankiId, $guid);
                          """;
        cmd.Parameters.AddWithValue("$collectionId", collectionId.ToString());
        cmd.Parameters.AddWithValue("$ankiId", ankiId);
        cmd.Parameters.AddWithValue("$guid", guid.ToString());
        cmd.ExecuteNonQuery();
    }
}
