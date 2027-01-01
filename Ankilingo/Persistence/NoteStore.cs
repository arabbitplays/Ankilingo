using System;
using System.Collections.Generic;
using Ankilingo.Models.Notes;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

public sealed class NoteStore : INoteStore
{
    private readonly SqliteDatabase _database;

    public NoteStore(SqliteDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public Note? Read(Guid id)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Front, Back, Type, Notes FROM Notes WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapNote(reader) : null;
    }

    public IReadOnlyList<Note> ReadAllFromDeck(Guid deckId)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT Id, Front, Back, Type, Notes
                          FROM Notes
                          WHERE DeckId = $deckId;
                          """;
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());

        var notes = new List<Note>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            notes.Add(MapNote(reader));
        }

        return notes;
    }

    private static Note MapNote(SqliteDataReader reader) =>
        new(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            reader.GetString(2),
            (NoteType)reader.GetInt32(3),
            reader.GetString(4));

    public void Upsert(Note note, Guid deckId)
    {
        ArgumentNullException.ThrowIfNull(note);

        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Notes (Id, DeckId, Front, Back, Type, Notes)
                          VALUES ($id, $deckId, $front, $back, $type, $notes)
                          ON CONFLICT(Id) DO UPDATE SET
                              DeckId = excluded.DeckId,
                              Front = excluded.Front,
                              Back = excluded.Back,
                              Type = excluded.Type,
                              Notes = excluded.Notes;
                          """;
        cmd.Parameters.AddWithValue("$deckId", deckId.ToString());
        AddContentParameters(cmd, note);
        cmd.ExecuteNonQuery();
    }

    public void Update(Note note)
    {
        ArgumentNullException.ThrowIfNull(note);

        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          UPDATE Notes
                          SET Front = $front, Back = $back, Type = $type, Notes = $notes
                          WHERE Id = $id;
                          """;
        AddContentParameters(cmd, note);
        cmd.ExecuteNonQuery();
    }

    private static void AddContentParameters(SqliteCommand cmd, Note note)
    {
        cmd.Parameters.AddWithValue("$id", note.Id.ToString());
        cmd.Parameters.AddWithValue("$front", note.Frontside);
        cmd.Parameters.AddWithValue("$back", note.Backside);
        cmd.Parameters.AddWithValue("$type", (int)note.Type);
        cmd.Parameters.AddWithValue("$notes", note.Notes);
    }

    public void Delete(Guid id)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Notes WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }
}
