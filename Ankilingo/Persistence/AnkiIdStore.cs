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

    public Dictionary<string, Guid> ReadAll()
    {
        using SqliteSession conn = _database.Open();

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
        using SqliteSession conn = _database.Open();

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
