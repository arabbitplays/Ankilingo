using System;
using System.Threading;
using Ankilingo.Models;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

/// <summary>
///     The application's SQLite database: owns the connection settings and the schema shared by
///     every store. Call <see cref="Initialize" /> once before the stores use it.
/// </summary>
public sealed class SqliteDatabase : IUnitOfWork
{
    private const string Schema = """
                                  CREATE TABLE IF NOT EXISTS Collections (
                                      Id TEXT PRIMARY KEY,
                                      Name TEXT NOT NULL UNIQUE COLLATE NOCASE
                                  );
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
                                  CREATE TABLE IF NOT EXISTS SelectedCollections (
                                      AccountId TEXT PRIMARY KEY,
                                      CollectionId TEXT NOT NULL,
                                      FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE,
                                      FOREIGN KEY (CollectionId) REFERENCES Collections(Id) ON DELETE CASCADE
                                  );
                                  CREATE TABLE IF NOT EXISTS Decks (
                                      Id TEXT PRIMARY KEY,
                                      CollectionId TEXT NOT NULL,
                                      Name TEXT NOT NULL COLLATE NOCASE,
                                      UNIQUE (CollectionId, Name),
                                      FOREIGN KEY (CollectionId) REFERENCES Collections(Id) ON DELETE CASCADE
                                  );
                                  CREATE TABLE IF NOT EXISTS Notes (
                                      Id TEXT PRIMARY KEY,
                                      DeckId TEXT NOT NULL,
                                      Front TEXT NOT NULL,
                                      Back TEXT NOT NULL,
                                      Type INTEGER NOT NULL DEFAULT 0,
                                      Notes TEXT NOT NULL DEFAULT '',
                                      FOREIGN KEY (DeckId) REFERENCES Decks(Id) ON DELETE CASCADE
                                  );
                                  CREATE INDEX IF NOT EXISTS IX_Notes_DeckId ON Notes (DeckId);
                                  CREATE TABLE IF NOT EXISTS Cards (
                                      Id TEXT PRIMARY KEY,
                                      NoteId TEXT NOT NULL,
                                      TemplateIdx INTEGER NOT NULL DEFAULT 0,
                                      FOREIGN KEY (NoteId) REFERENCES Notes(Id) ON DELETE CASCADE
                                  );
                                  CREATE INDEX IF NOT EXISTS IX_Cards_NoteId ON Cards (NoteId);
                                  CREATE TABLE IF NOT EXISTS CardProgress (
                                      CardId TEXT NOT NULL,
                                      AccountId TEXT NOT NULL,
                                      ProgressState INTEGER NOT NULL,
                                      ProgressLevel INTEGER NOT NULL,
                                      DueUtc TEXT NOT NULL,
                                      Lapses INTEGER NOT NULL DEFAULT 0,
                                      PRIMARY KEY (CardId, AccountId),
                                      FOREIGN KEY (CardId) REFERENCES Cards(Id) ON DELETE CASCADE,
                                      FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE
                                  );
                                  CREATE INDEX IF NOT EXISTS IX_CardProgress_AccountId ON CardProgress (AccountId);
                                  CREATE TABLE IF NOT EXISTS DeckUnlocks (
                                      AccountId TEXT NOT NULL,
                                      DeckId TEXT NOT NULL,
                                      PRIMARY KEY (AccountId, DeckId),
                                      FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE,
                                      FOREIGN KEY (DeckId) REFERENCES Decks(Id) ON DELETE CASCADE
                                  );
                                  CREATE TABLE IF NOT EXISTS AnkiIds (
                                      CollectionId TEXT NOT NULL,
                                      AnkiId TEXT NOT NULL,
                                      Guid TEXT NOT NULL,
                                      PRIMARY KEY (CollectionId, AnkiId),
                                      FOREIGN KEY (CollectionId) REFERENCES Collections(Id) ON DELETE CASCADE
                                  );
                                  CREATE TABLE IF NOT EXISTS MutedHelpers (
                                      AccountId TEXT NOT NULL,
                                      HelperId TEXT NOT NULL,
                                      PRIMARY KEY (AccountId, HelperId),
                                      FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE
                                  );
                                  CREATE TABLE IF NOT EXISTS QuestInstances (
                                      AccountId TEXT NOT NULL,
                                      WeekStart TEXT NOT NULL,
                                      QuestId TEXT NOT NULL,
                                      Progress INTEGER NOT NULL,
                                      RewardClaimed INTEGER NOT NULL DEFAULT 0,
                                      PRIMARY KEY (AccountId, WeekStart, QuestId),
                                      FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE
                                  );
                                  CREATE TABLE IF NOT EXISTS StandardSessions (
                                      AccountId TEXT NOT NULL,
                                      CollectionId TEXT NOT NULL,
                                      SessionDate TEXT NOT NULL,
                                      CreatedAt TEXT NOT NULL,
                                      CardsAnswered INTEGER NOT NULL,
                                      CompletedCards INTEGER NOT NULL,
                                      Lapses INTEGER NOT NULL,
                                      Finished INTEGER NOT NULL,
                                      PRIMARY KEY (AccountId, CollectionId, SessionDate),
                                      FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE,
                                      FOREIGN KEY (CollectionId) REFERENCES Collections(Id) ON DELETE CASCADE
                                  );
                                  CREATE TABLE IF NOT EXISTS StandardSessionCards (
                                      AccountId TEXT NOT NULL,
                                      CollectionId TEXT NOT NULL,
                                      SessionDate TEXT NOT NULL,
                                      CardId TEXT NOT NULL,
                                      Position INTEGER NOT NULL,
                                      Kind INTEGER NOT NULL,
                                      Status INTEGER NOT NULL,
                                      PRIMARY KEY (AccountId, CollectionId, SessionDate, CardId),
                                      FOREIGN KEY (AccountId, CollectionId, SessionDate)
                                          REFERENCES StandardSessions(AccountId, CollectionId, SessionDate) ON DELETE CASCADE,
                                      FOREIGN KEY (CardId) REFERENCES Cards(Id) ON DELETE CASCADE
                                  );
                                  CREATE INDEX IF NOT EXISTS IX_StandardSessionCards_CardId ON StandardSessionCards (CardId);
                                  CREATE TABLE IF NOT EXISTS Highscores (
                                      AccountId TEXT NOT NULL,
                                      CollectionId TEXT NOT NULL,
                                      GameId TEXT NOT NULL,
                                      Highscore INTEGER NOT NULL DEFAULT 0,
                                      PRIMARY KEY (AccountId, CollectionId, GameId),
                                      FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE,
                                      FOREIGN KEY (CollectionId) REFERENCES Collections(Id) ON DELETE CASCADE
                                  );
                                  """;

    /// <summary>Ids per <c>IN (...)</c> query, well below SQLite's limit on parameters per statement.</summary>
    public const int MaxIdsPerQuery = 500;

    private readonly string _connectionString;
    private readonly AsyncLocal<SqliteSession?> _unitOfWork = new();

    public SqliteDatabase(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = true
        }.ToString();
    }

    /// <summary>Switches the database to write-ahead logging and creates missing tables.</summary>
    public void Initialize()
    {
        using SqliteConnection conn = OpenConnection();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = $"""
                           PRAGMA journal_mode = WAL;
                           {Schema}
                           """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    ///     Opens a session for a store operation: the running unit of work's session, or a new
    ///     connection outside of one.
    /// </summary>
    public SqliteSession Open() =>
        _unitOfWork.Value is { } unitOfWork
            ? unitOfWork.Share()
            : new SqliteSession(OpenConnection(), transaction: null, ownsConnection: true);

    public void Run(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (_unitOfWork.Value is not null)
        {
            work();
            return;
        }

        using SqliteConnection connection = OpenConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();
        _unitOfWork.Value = new SqliteSession(connection, transaction, ownsConnection: false);
        try
        {
            work();
            transaction.Commit();
        }
        finally
        {
            _unitOfWork.Value = null;
        }
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
                          PRAGMA synchronous = NORMAL;
                          PRAGMA busy_timeout = 5000;
                          """;
        cmd.ExecuteNonQuery();
        return conn;
    }
}
