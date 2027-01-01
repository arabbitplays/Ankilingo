using System;
using System.Collections.Generic;
using System.Globalization;
using Ankilingo.Models.Modes.Standard;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class StandardSessionStore : IStandardSessionStore
{
    private readonly SqliteDatabase _database;

    public StandardSessionStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public StoredStandardSession? Read(Guid accountId, Guid collectionId, DateOnly date)
    {
        using SqliteSession conn = _database.Open();

        using var header = conn.CreateCommand();
        header.CommandText = """
                             SELECT CreatedAt, CardsAnswered, CompletedCards, Lapses, Finished
                             FROM StandardSessions
                             WHERE AccountId = $accountId AND CollectionId = $collectionId AND SessionDate = $date;
                             """;
        AddKey(header, accountId, collectionId, date);

        DateTimeOffset createdAt;
        int cardsAnswered, completedCards, lapses;
        bool finished;
        using (var reader = header.ExecuteReader())
        {
            if (!reader.Read())
                return null;

            createdAt = DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture);
            cardsAnswered = reader.GetInt32(1);
            completedCards = reader.GetInt32(2);
            lapses = reader.GetInt32(3);
            finished = reader.GetInt32(4) != 0;
        }

        using var cardsCmd = conn.CreateCommand();
        cardsCmd.CommandText = """
                               SELECT CardId, Kind, Status
                               FROM StandardSessionCards
                               WHERE AccountId = $accountId AND CollectionId = $collectionId AND SessionDate = $date
                               ORDER BY Position;
                               """;
        AddKey(cardsCmd, accountId, collectionId, date);

        var cards = new List<StoredStandardSessionCard>();
        using (var reader = cardsCmd.ExecuteReader())
        {
            while (reader.Read())
            {
                cards.Add(new StoredStandardSessionCard(
                    Guid.Parse(reader.GetString(0)),
                    (StandardSessionCardKind)reader.GetInt32(1),
                    (StandardSessionCardStatus)reader.GetInt32(2)));
            }
        }

        return new StoredStandardSession(
            collectionId, date, createdAt, cardsAnswered, completedCards, lapses, finished, cards);
    }

    public void Save(Guid accountId, StoredStandardSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        _database.Run(() =>
        {
            using SqliteSession conn = _database.Open();

            using (var cleanup = conn.CreateCommand())
            {
                cleanup.CommandText = """
                                      DELETE FROM StandardSessions
                                      WHERE AccountId = $accountId
                                        AND (SessionDate < $date OR (CollectionId = $collectionId AND SessionDate = $date));
                                      """;
                AddKey(cleanup, accountId, session.CollectionId, session.Date);
                cleanup.ExecuteNonQuery();
            }

            using (var header = conn.CreateCommand())
            {
                header.CommandText = """
                                     INSERT INTO StandardSessions
                                         (AccountId, CollectionId, SessionDate, CreatedAt, CardsAnswered, CompletedCards, Lapses, Finished)
                                     VALUES ($accountId, $collectionId, $date, $createdAt, $cardsAnswered, $completedCards, $lapses, $finished);
                                     """;
                AddKey(header, accountId, session.CollectionId, session.Date);
                header.Parameters.AddWithValue("$createdAt", session.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
                header.Parameters.AddWithValue("$cardsAnswered", session.CardsAnswered);
                header.Parameters.AddWithValue("$completedCards", session.CompletedCards);
                header.Parameters.AddWithValue("$lapses", session.Lapses);
                header.Parameters.AddWithValue("$finished", session.Finished ? 1 : 0);
                header.ExecuteNonQuery();
            }

            using var insert = conn.CreateCommand();
            insert.CommandText = """
                                 INSERT OR IGNORE INTO StandardSessionCards
                                     (AccountId, CollectionId, SessionDate, CardId, Position, Kind, Status)
                                 SELECT $accountId, $collectionId, $date, $cardId, $position, $kind, $status
                                 WHERE EXISTS (SELECT 1 FROM Cards WHERE Id = $cardId);
                                 """;
            AddKey(insert, accountId, session.CollectionId, session.Date);
            SqliteParameter cardId = insert.Parameters.Add("$cardId", SqliteType.Text);
            SqliteParameter position = insert.Parameters.Add("$position", SqliteType.Integer);
            SqliteParameter kind = insert.Parameters.Add("$kind", SqliteType.Integer);
            SqliteParameter status = insert.Parameters.Add("$status", SqliteType.Integer);
            for (int i = 0; i < session.Cards.Count; i++)
            {
                StoredStandardSessionCard card = session.Cards[i];
                cardId.Value = card.CardId.ToString();
                position.Value = i;
                kind.Value = (int)card.Kind;
                status.Value = (int)card.Status;
                insert.ExecuteNonQuery();
            }
        });
    }

    private static void AddKey(SqliteCommand cmd, Guid accountId, Guid collectionId, DateOnly date)
    {
        cmd.Parameters.AddWithValue("$accountId", accountId.ToString());
        cmd.Parameters.AddWithValue("$collectionId", collectionId.ToString());
        cmd.Parameters.AddWithValue("$date", date.ToString("O", CultureInfo.InvariantCulture));
    }
}
