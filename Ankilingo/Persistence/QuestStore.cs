using System;
using System.Collections.Generic;
using System.Globalization;
using Ankilingo.Models.Quests;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class QuestStore : IQuestStore
{
    private readonly SqliteDatabase _database;

    public QuestStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public IReadOnlyList<StoredQuestInstance> ReadWeek(Guid accountId, DateOnly weekStart)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT QuestId, Progress, RewardClaimed
                          FROM QuestInstances
                          WHERE AccountId = $accountId AND WeekStart = $weekStart
                          ORDER BY QuestId;
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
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

    public void SaveWeek(Guid accountId, DateOnly weekStart, IReadOnlyList<StoredQuestInstance> instances)
    {
        ArgumentNullException.ThrowIfNull(instances);

        _database.Run(() =>
        {
            using SqliteSession conn = _database.Open();

            using (var delete = conn.CreateCommand())
            {
                delete.CommandText = "DELETE FROM QuestInstances WHERE AccountId = $accountId AND WeekStart = $weekStart;";
                delete.Parameters.AddWithValue("$accountId", accountId.ToString());
                delete.Parameters.AddWithValue("$weekStart", FormatDate(weekStart));
                delete.ExecuteNonQuery();
            }

            using (var insert = conn.CreateCommand())
            {
                insert.CommandText = """
                                     INSERT INTO QuestInstances (AccountId, WeekStart, QuestId, Progress, RewardClaimed)
                                     VALUES ($accountId, $weekStart, $questId, $progress, $rewardClaimed);
                                     """;
                insert.Parameters.AddWithValue("$accountId", accountId.ToString());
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
        });
    }

    private static string FormatDate(DateOnly date) =>
        date.ToString("O", CultureInfo.InvariantCulture);
}
