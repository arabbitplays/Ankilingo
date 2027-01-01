using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;
using Ankilingo.Models.progress;
using Ankilingo.Persistence;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Models.backlog;

public sealed class CardStore : ICardContentStore
{
    private readonly string _connectionString;

    public CardStore(string dbPath)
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

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                              PRAGMA journal_mode = WAL;
                              PRAGMA synchronous = NORMAL;
                              PRAGMA busy_timeout = 5000;
                              CREATE TABLE IF NOT EXISTS Cards (
                                  Id TEXT PRIMARY KEY,
                                  NoteId TEXT NOT NULL,
                                  Front TEXT NOT NULL,
                                  Back TEXT NOT NULL,
                                  TemplateIdx INTEGER NOT NULL DEFAULT 0,
                                  Notes TEXT NOT NULL DEFAULT ''
                              );
                              """;
            cmd.ExecuteNonQuery();
        }

        MigrateLegacyProgressColumns(conn);
    }

    public Card? Read(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, NoteId, Front, Back, TemplateIdx, Notes
                          FROM Cards
                          WHERE Id = $id;
                          """;
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapCard(reader) : null;
    }

    public IReadOnlyList<Card> ReadAll()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, NoteId, Front, Back, TemplateIdx, Notes FROM Cards;";
        return ReadCards(cmd);
    }

    public IReadOnlyList<Card> ReadAllFromDeck(Guid deckId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT c.Id, c.NoteId, c.Front, c.Back, c.TemplateIdx, c.Notes
                          FROM Cards c
                          INNER JOIN DeckNotes dn ON dn.NoteId = c.NoteId
                          WHERE dn.DeckId = $deckId;
                          """;
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());

        return ReadCards(cmd);
    }

    public IReadOnlyList<Card> ReadAllFromNote(Guid noteId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, NoteId, Front, Back, TemplateIdx, Notes
                          FROM Cards
                          WHERE NoteId = $noteId;
                          """;
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());

        return ReadCards(cmd);
    }

    public void Upsert(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Cards (Id, NoteId, Front, Back, TemplateIdx, Notes)
                          VALUES ($id, $noteId, $front, $back, $templateIdx, $notes)
                          ON CONFLICT(Id) DO UPDATE SET
                              NoteId = excluded.NoteId,
                              Front = excluded.Front,
                              Back = excluded.Back,
                              TemplateIdx = excluded.TemplateIdx,
                              Notes = excluded.Notes;
                          """;
        cmd.Parameters.AddWithValue("$id", card.Id.ToString());
        cmd.Parameters.AddWithValue("$noteId", card.NoteId.ToString());
        cmd.Parameters.AddWithValue("$front", card.Frontside);
        cmd.Parameters.AddWithValue("$back", card.Backside);
        cmd.Parameters.AddWithValue("$templateIdx", card.TemplateIdx);
        cmd.Parameters.AddWithValue("$notes", card.Notes);

        cmd.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Cards WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    private static List<Card> ReadCards(SqliteCommand cmd)
    {
        var cards = new List<Card>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            cards.Add(MapCard(reader));
        }

        return cards;
    }

    private static Card MapCard(SqliteDataReader reader)
    {
        var cardId = Guid.Parse(reader.GetString(0));
        var noteId = Guid.Parse(reader.GetString(1));
        var front = reader.GetString(2);
        var back = reader.GetString(3);
        var templateIdx = reader.GetInt32(4);
        var notes = reader.GetString(5);

        // Content only: the account-scoped card store fills in the account's progress.
        return new Card(cardId, noteId, Progress.Create(), DateTimeOffset.MinValue, front, back, templateIdx, 0, notes);
    }

    /// <summary>
    ///     Moves progress stored on cards by versions before account-specific progress into
    ///     <c>CardProgress</c>, for every existing account, then drops the progress columns.
    /// </summary>
    private static void MigrateLegacyProgressColumns(SqliteConnection conn)
    {
        HashSet<string> columns = ReadColumnNames(conn, "Cards");
        if (!columns.Contains("ProgressState"))
            return;

        using (var foreignKeysOff = conn.CreateCommand())
        {
            foreignKeysOff.CommandText = "PRAGMA foreign_keys = OFF;";
            foreignKeysOff.ExecuteNonQuery();
        }

        using var transaction = conn.BeginTransaction();
        using (var migrate = conn.CreateCommand())
        {
            migrate.Transaction = transaction;
            string templateColumn = columns.Contains("TemplateIdx") ? "TemplateIdx" : "0";
            string notesColumn = columns.Contains("Notes") ? "Notes" : "''";
            string lapsesColumn = columns.Contains("Lapses") ? "c.Lapses" : "0";
            string copyProgress = ReadColumnNames(conn, "Accounts").Count == 0
                ? string.Empty
                : $"""
                   INSERT OR IGNORE INTO CardProgress (CardId, AccountId, ProgressState, ProgressLevel, DueUtc, Lapses)
                   SELECT c.Id, a.Id, c.ProgressState, c.ProgressLevel, c.DueUtc, {lapsesColumn}
                   FROM Cards c CROSS JOIN Accounts a;
                   """;
            migrate.CommandText = $"""
                                   {CardProgressStore.CreateTableSql}
                                   {copyProgress}
                                   CREATE TABLE Cards_migrated (
                                       Id TEXT PRIMARY KEY,
                                       NoteId TEXT NOT NULL,
                                       Front TEXT NOT NULL,
                                       Back TEXT NOT NULL,
                                       TemplateIdx INTEGER NOT NULL DEFAULT 0,
                                       Notes TEXT NOT NULL DEFAULT ''
                                   );
                                   INSERT INTO Cards_migrated (Id, NoteId, Front, Back, TemplateIdx, Notes)
                                   SELECT Id, NoteId, Front, Back, {templateColumn}, {notesColumn}
                                   FROM Cards;
                                   DROP TABLE Cards;
                                   ALTER TABLE Cards_migrated RENAME TO Cards;
                                   """;
            migrate.ExecuteNonQuery();
        }

        transaction.Commit();

        using var foreignKeysOn = conn.CreateCommand();
        foreignKeysOn.CommandText = "PRAGMA foreign_keys = ON;";
        foreignKeysOn.ExecuteNonQuery();
    }

    private static HashSet<string> ReadColumnNames(SqliteConnection conn, string tableName)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({tableName});";
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            columns.Add(reader.GetString(1));
        }

        return columns;
    }
}
