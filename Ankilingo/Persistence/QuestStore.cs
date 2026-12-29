using System;
using System.Collections.Generic;
using System.Globalization;
using Ankilingo.Models.quests;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class QuestStore : IQuestStore
{
    private readonly string _connectionString;

    public QuestStore(string dbPath)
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
                          CREATE TABLE IF NOT EXISTS QuestInstances (
                              WeekStart TEXT NOT NULL,
                              QuestId TEXT NOT NULL,
                              Progress INTEGER NOT NULL,
                              RewardClaimed INTEGER NOT NULL DEFAULT 0,
                              PRIMARY KEY (WeekStart, QuestId)
                          );
                          """;
        cmd.ExecuteNonQuery();

        using var alter = conn.CreateCommand();
        alter.CommandText =
            "ALTER TABLE QuestInstances ADD COLUMN RewardClaimed INTEGER NOT NULL DEFAULT 0;";
        try
        {
            alter.ExecuteNonQuery();
        }
        catch (SqliteException)
        {
            // Column already exists.
        }
    }

    public IReadOnlyList<StoredQuestInstance> ReadWeek(DateOnly weekStart)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT QuestId, Progress, RewardClaimed
                          FROM QuestInstances
                          WHERE WeekStart = $weekStart
                          ORDER BY QuestId;
                          """;
        cmd.Parameters.AddWithValue("$weekStart", FormatDate(weekStart));

        var instances = new List<StoredQuestInstance>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            instances.Add(new StoredQuestInstance(
                Guid.Parse(reader.GetString(0)),
                reader.GetInt32(1),
                reader.GetInt32(2) != 0));
        }

        return instances;
    }

    public void SaveWeek(DateOnly weekStart, IReadOnlyList<StoredQuestInstance> instances)
    {
        ArgumentNullException.ThrowIfNull(instances);

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var tx = conn.BeginTransaction();
        using (var delete = conn.CreateCommand())
        {
            delete.Transaction = tx;
            delete.CommandText = "DELETE FROM QuestInstances WHERE WeekStart = $weekStart;";
            delete.Parameters.AddWithValue("$weekStart", FormatDate(weekStart));
            delete.ExecuteNonQuery();
        }

        using (var insert = conn.CreateCommand())
        {
            insert.Transaction = tx;
            insert.CommandText = """
                                 INSERT INTO QuestInstances (WeekStart, QuestId, Progress, RewardClaimed)
                                 VALUES ($weekStart, $questId, $progress, $rewardClaimed);
                                 """;
            var weekParam = insert.Parameters.Add("$weekStart", SqliteType.Text);
            var questIdParam = insert.Parameters.Add("$questId", SqliteType.Text);
            var progressParam = insert.Parameters.Add("$progress", SqliteType.Integer);
            var claimedParam = insert.Parameters.Add("$rewardClaimed", SqliteType.Integer);
            weekParam.Value = FormatDate(weekStart);

            foreach (StoredQuestInstance instance in instances)
            {
                questIdParam.Value = instance.QuestId.ToString();
                progressParam.Value = instance.Progress;
                claimedParam.Value = instance.RewardClaimed ? 1 : 0;
                insert.ExecuteNonQuery();
            }
        }

        tx.Commit();
    }

    private static string FormatDate(DateOnly date) =>
        date.ToString("O", CultureInfo.InvariantCulture);
}
