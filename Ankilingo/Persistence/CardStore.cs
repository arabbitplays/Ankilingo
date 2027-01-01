using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class CardStore : ICardContentStore
{
    /// <summary>A card row with the sides and notes of its note, which its content is rendered from.</summary>
    private const string SelectCards = """
                                       SELECT c.Id, c.NoteId, c.TemplateIdx, n.Front, n.Back, n.Notes
                                       FROM Cards c
                                       INNER JOIN Notes n ON n.Id = c.NoteId
                                       """;

    private readonly SqliteDatabase _database;

    public CardStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public CardContent? Read(Guid id)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectCards} WHERE c.Id = $id;";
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

            cmd.CommandText = $"{SelectCards} WHERE c.Id IN ({string.Join(", ", parameterNames)});";
            cards.AddRange(ReadCards(cmd));
        }

        return cards;
    }

    public IReadOnlyList<CardContent> ReadAllFromDeck(Guid deckId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectCards} WHERE n.DeckId = $deckId;";
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());

        return ReadCards(cmd);
    }

    public IReadOnlyList<CardContent> ReadAllFromNote(Guid noteId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectCards} WHERE c.NoteId = $noteId;";
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());

        return ReadCards(cmd);
    }

    public void Upsert(Guid id, Guid noteId, int templateIdx)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Cards (Id, NoteId, TemplateIdx)
                          VALUES ($id, $noteId, $templateIdx)
                          ON CONFLICT(Id) DO UPDATE SET
                              NoteId = excluded.NoteId,
                              TemplateIdx = excluded.TemplateIdx;
                          """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$noteId", noteId.ToString());
        cmd.Parameters.AddWithValue("$templateIdx", templateIdx);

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

    private static CardContent MapCard(SqliteDataReader reader) => CardContent.FromNote(
        id: Guid.Parse(reader.GetString(0)),
        noteId: Guid.Parse(reader.GetString(1)),
        templateIdx: reader.GetInt32(2),
        noteFrontside: reader.GetString(3),
        noteBackside: reader.GetString(4),
        notes: reader.GetString(5));
}
