using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class CardStore : ICardContentStore
{
    private readonly SqliteDatabase _database;

    public CardStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public CardContent? Read(Guid id)
    {
        using SqliteSession conn = _database.Open();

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

    public IReadOnlyList<CardContent> ReadMany(IReadOnlyCollection<Guid> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
            return [];

        using SqliteSession conn = _database.Open();

        var cards = new List<CardContent>(ids.Count);
        foreach (Guid[] chunk in ids.Chunk(SqliteDatabase.MaxIdsPerQuery))
        {
            using var cmd = conn.CreateCommand();
            var parameterNames = new List<string>(chunk.Length);
            foreach (Guid id in chunk)
            {
                string name = "$id" + parameterNames.Count;
                parameterNames.Add(name);
                cmd.Parameters.AddWithValue(name, id.ToString());
            }

            cmd.CommandText = $"""
                               SELECT Id, NoteId, Front, Back, TemplateIdx, Notes
                               FROM Cards
                               WHERE Id IN ({string.Join(", ", parameterNames)});
                               """;
            cards.AddRange(ReadCards(cmd));
        }

        return cards;
    }

    public IReadOnlyList<CardContent> ReadAllFromDeck(Guid deckId)
    {
        using SqliteSession conn = _database.Open();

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

    public IReadOnlyList<CardContent> ReadAllFromNote(Guid noteId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, NoteId, Front, Back, TemplateIdx, Notes
                          FROM Cards
                          WHERE NoteId = $noteId;
                          """;
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());

        return ReadCards(cmd);
    }

    public void Upsert(CardContent card)
    {
        ArgumentNullException.ThrowIfNull(card);

        using SqliteSession conn = _database.Open();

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
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Cards WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    private static List<CardContent> ReadCards(SqliteCommand cmd)
    {
        var cards = new List<CardContent>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            cards.Add(MapCard(reader));
        }

        return cards;
    }

    private static CardContent MapCard(SqliteDataReader reader) => new(
        Guid.Parse(reader.GetString(0)),
        Guid.Parse(reader.GetString(1)),
        reader.GetString(2),
        reader.GetString(3),
        reader.GetInt32(4),
        reader.GetString(5));
}
