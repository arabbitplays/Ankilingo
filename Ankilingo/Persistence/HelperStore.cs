using System;
using System.Collections.Generic;
using Ankilingo.Models.Helpers;

namespace Ankilingo.Persistence;

public sealed class HelperStore : IMutedHelperStore
{
    private readonly SqliteDatabase _database;

    public HelperStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public IReadOnlySet<string> ReadMutedHelpers(Guid accountId)
    {
        using SqliteSession conn = _database.Open();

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
        using SqliteSession conn = _database.Open();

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
        using SqliteSession conn = _database.Open();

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
