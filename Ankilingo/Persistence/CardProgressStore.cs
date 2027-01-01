using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ankilingo.Models.Scheduling;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class CardProgressStore : ICardProgressStore
{

    private readonly SqliteDatabase _database;

    public CardProgressStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public CardProgress? Read(Guid cardId, Guid accountId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT CardId, AccountId, ProgressState, ProgressLevel, DueUtc, Lapses
                          FROM CardProgress
                          WHERE CardId = $cardId AND AccountId = $accountId;
                          """;
        cmd.Parameters.AddWithValue("$cardId", cardId.ToString());
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public IReadOnlyList<CardProgress> ReadAll(Guid accountId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT CardId, AccountId, ProgressState, ProgressLevel, DueUtc, Lapses
                          FROM CardProgress
                          WHERE AccountId = $accountId;
                          """;
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        return ReadAll(cmd);
    }

    public IReadOnlyList<CardProgress> ReadMany(Guid accountId, IReadOnlyCollection<Guid> cardIds)
    {
        ArgumentNullException.ThrowIfNull(cardIds);
        if (cardIds.Count == 0)
            return [];

        using SqliteSession conn = _database.Open();

        var result = new List<CardProgress>();
        foreach (Guid[] chunk in cardIds.Chunk(SqliteDatabase.MaxIdsPerQuery))
        {
            using var cmd = conn.CreateCommand();
            var parameterNames = new List<string>(chunk.Length);
            foreach (Guid cardId in chunk)
            {
                string name = "$card" + parameterNames.Count;
                parameterNames.Add(name);
                cmd.Parameters.AddWithValue(name, cardId.ToString());
            }

            cmd.CommandText = $"""
                               SELECT CardId, AccountId, ProgressState, ProgressLevel, DueUtc, Lapses
                               FROM CardProgress
                               WHERE AccountId = $accountId AND CardId IN ({string.Join(", ", parameterNames)});
                               """;
            cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
            result.AddRange(ReadAll(cmd));
        }

        return result;
    }

    public void Upsert(CardProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        if (progress.CardId == Guid.Empty)
            throw new ArgumentException("Card id cannot be empty.", nameof(progress));
        if (progress.AccountId == Guid.Empty)
            throw new ArgumentException("Account id cannot be empty.", nameof(progress));
        if (progress.Progress is null)
            throw new ArgumentException("Progress cannot be null.", nameof(progress));
        if (progress.Lapses < 0)
            throw new ArgumentOutOfRangeException(nameof(progress), progress.Lapses, "Lapses cannot be negative.");

        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO CardProgress (CardId, AccountId, ProgressState, ProgressLevel, DueUtc, Lapses)
                          VALUES ($cardId, $accountId, $progressState, $progressLevel, $dueUtc, $lapses)
                          ON CONFLICT(CardId, AccountId) DO UPDATE SET
                              ProgressState = excluded.ProgressState,
                              ProgressLevel = excluded.ProgressLevel,
                              DueUtc = excluded.DueUtc,
                              Lapses = excluded.Lapses;
                          """;
        cmd.Parameters.AddWithValue("$cardId", progress.CardId.ToString());
        cmd.Parameters.AddWithValue("$accountId", progress.AccountId.ToString());
        cmd.Parameters.AddWithValue("$progressState", (int)progress.Progress.State);
        cmd.Parameters.AddWithValue("$progressLevel", progress.Progress.ProgressLevel);
        cmd.Parameters.AddWithValue("$dueUtc",
            progress.DueUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$lapses", progress.Lapses);
        cmd.ExecuteNonQuery();
    }

    public void Delete(Guid cardId, Guid accountId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM CardProgress WHERE CardId = $cardId AND AccountId = $accountId;";
        cmd.Parameters.AddWithValue("$cardId", cardId.ToString());
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.ExecuteNonQuery();
    }

    private static IReadOnlyList<CardProgress> ReadAll(SqliteCommand cmd)
    {
        var result = new List<CardProgress>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(Map(reader));
        }

        return result;
    }

    private static CardProgress Map(SqliteDataReader reader) =>
        new(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            new Progress((ProgressState)reader.GetInt32(2), reader.GetInt32(3)),
            DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
            reader.GetInt32(5));
}
