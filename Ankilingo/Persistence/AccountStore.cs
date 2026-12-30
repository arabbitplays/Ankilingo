using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ankilingo.Models.accounts;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Models.accounts;

public sealed class AccountStore : IAccountStore
{
    private readonly string _connectionString;

    public AccountStore(string dbPath)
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
                          CREATE TABLE IF NOT EXISTS Accounts (
                              Id TEXT PRIMARY KEY,
                              Name TEXT NOT NULL,
                              StreakStart TEXT NOT NULL,
                              StreakLength INTEGER NOT NULL,
                              Coins INTEGER NOT NULL,
                              StreakFreezes INTEGER NOT NULL,
                              FreezeDays TEXT NOT NULL DEFAULT '',
                              OwnedAssets TEXT NOT NULL DEFAULT 'WhiteCat',
                              SelectedHelperSkin TEXT NOT NULL DEFAULT 'WhiteCat',
                              SelectedHelperAccessory TEXT NOT NULL DEFAULT '',
                              Xp INTEGER NOT NULL DEFAULT 0,
                              DoubleXpUntil TEXT NOT NULL DEFAULT ''
                          );
                          """;
        cmd.ExecuteNonQuery();

        AddColumnIfMissing(conn, "FreezeDays", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(conn, "OwnedAssets", $"TEXT NOT NULL DEFAULT '{Account.StandardHelperSkin}'");
        AddColumnIfMissing(conn, "SelectedHelperSkin", $"TEXT NOT NULL DEFAULT '{Account.StandardHelperSkin}'");
        AddColumnIfMissing(conn, "SelectedHelperAccessory", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(conn, "Xp", "INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(conn, "DoubleXpUntil", "TEXT NOT NULL DEFAULT ''");
    }

    private static void AddColumnIfMissing(SqliteConnection conn, string columnName, string columnDefinition)
    {
        using var alter = conn.CreateCommand();
        alter.CommandText = $"ALTER TABLE Accounts ADD COLUMN {columnName} {columnDefinition};";
        try
        {
            alter.ExecuteNonQuery();
        }
        catch (SqliteException)
        {
            // Column already exists.
        }
    }

    public Account? Read(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, Name, StreakStart, StreakLength, Coins, StreakFreezes, FreezeDays,
                                 OwnedAssets, SelectedHelperSkin, SelectedHelperAccessory, Xp, DoubleXpUntil
                          FROM Accounts
                          WHERE Id = $id;
                          """;
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapAccount(reader) : null;
    }

    public Account[] ReadAll()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            """
            SELECT Id, Name, StreakStart, StreakLength, Coins, StreakFreezes, FreezeDays,
                   OwnedAssets, SelectedHelperSkin, SelectedHelperAccessory, Xp, DoubleXpUntil
            FROM Accounts;
            """;

        var accounts = new List<Account>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            accounts.Add(MapAccount(reader));
        }

        return accounts.ToArray();
    }

    public void Upsert(Account account)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Accounts (Id, Name, StreakStart, StreakLength, Coins, StreakFreezes, FreezeDays,
                                                OwnedAssets, SelectedHelperSkin, SelectedHelperAccessory, Xp, DoubleXpUntil)
                          VALUES ($id, $name, $streakStart, $streakLength, $coins, $streakFreezes, $freezeDays,
                                  $ownedAssets, $selectedHelperSkin, $selectedHelperAccessory, $xp, $doubleXpUntil)
                          ON CONFLICT(Id) DO UPDATE SET
                              Name = excluded.Name,
                              StreakStart = excluded.StreakStart,
                              StreakLength = excluded.StreakLength,
                              Coins = excluded.Coins,
                              StreakFreezes = excluded.StreakFreezes,
                              FreezeDays = excluded.FreezeDays,
                              OwnedAssets = excluded.OwnedAssets,
                              SelectedHelperSkin = excluded.SelectedHelperSkin,
                              SelectedHelperAccessory = excluded.SelectedHelperAccessory,
                              Xp = excluded.Xp,
                              DoubleXpUntil = excluded.DoubleXpUntil;
                          """;
        cmd.Parameters.AddWithValue("$id", account.Id.ToString());
        cmd.Parameters.AddWithValue("$name", account.Name);
        cmd.Parameters.AddWithValue("$streakStart", FormatDate(account.Streak.StartDate));
        cmd.Parameters.AddWithValue("$streakLength", account.Streak.Length);
        cmd.Parameters.AddWithValue("$coins", account.Coins);
        cmd.Parameters.AddWithValue("$streakFreezes", account.StreakFreezes);
        cmd.Parameters.AddWithValue("$freezeDays", FormatFreezeDays(account.Streak.FreezeDays));
        cmd.Parameters.AddWithValue("$ownedAssets", FormatOwnedAssets(account.OwnedAssets));
        cmd.Parameters.AddWithValue("$selectedHelperSkin", account.SelectedHelperSkin);
        cmd.Parameters.AddWithValue("$selectedHelperAccessory", account.SelectedHelperAccessory ?? string.Empty);
        cmd.Parameters.AddWithValue("$xp", account.Xp);
        cmd.Parameters.AddWithValue("$doubleXpUntil", FormatTimestamp(account.DoubleXpUntilUtc));
        cmd.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Accounts WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    private static Account MapAccount(SqliteDataReader reader)
    {
        var id = Guid.Parse(reader.GetString(0));
        string name = reader.GetString(1);
        var streak = new Streak(
            DateOnly.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
            reader.GetInt32(3),
            ParseFreezeDays(reader.GetString(6)));
        int coins = reader.GetInt32(4);
        int streakFreezes = reader.GetInt32(5);
        string[] ownedAssets = ParseOwnedAssets(reader.GetString(7));
        string selectedHelperSkin = reader.GetString(8);
        string selectedHelperAccessory = reader.GetString(9);
        long xp = reader.GetInt64(10);
        DateTimeOffset? doubleXpUntilUtc = ParseTimestamp(reader.GetString(11));

        return new Account(
            id,
            name,
            streak,
            coins,
            (int)xp,
            streakFreezes,
            ownedAssets,
            selectedHelperSkin,
            selectedHelperAccessory,
            doubleXpUntilUtc);
    }

    private static string FormatDate(DateOnly date) =>
        date.ToString("O", CultureInfo.InvariantCulture);

    private static string FormatTimestamp(DateTimeOffset? timestamp) =>
        timestamp?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) ?? string.Empty;

    private static DateTimeOffset? ParseTimestamp(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();

    private static string FormatFreezeDays(IEnumerable<DateOnly> days) =>
        string.Join(",", days.Select(FormatDate));

    private static string FormatOwnedAssets(IEnumerable<string> assets) =>
        string.Join(",", assets);

    private static string[] ParseOwnedAssets(string value) =>
        string.IsNullOrEmpty(value)
            ? []
            : value
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToArray();

    private static DateOnly[] ParseFreezeDays(string value) =>
        string.IsNullOrEmpty(value)
            ? []
            : value
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => DateOnly.Parse(part, CultureInfo.InvariantCulture))
                .ToArray();
}
