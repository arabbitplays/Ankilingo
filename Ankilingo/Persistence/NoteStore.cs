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
                          SELECT n.Id, n.Front, n.Back, n.Type, n.Notes
                          FROM Notes n
                          INNER JOIN DeckNotes dn ON dn.NoteId = n.Id
                          WHERE dn.DeckId = $deckId;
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

    public void Upsert(Note note)
    {
        using SqliteSession conn = _database.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Notes (Id, Front, Back, Type, Notes)
                          VALUES ($id, $front, $back, $type, $notes)
                          ON CONFLICT(Id) DO UPDATE SET
                              Front = excluded.Front,
                              Back = excluded.Back,
                              Type = excluded.Type,
                              Notes = excluded.Notes;
                          """;
        cmd.Parameters.AddWithValue("$id", note.Id.ToString());
        cmd.Parameters.AddWithValue("$front", note.Frontside);
        cmd.Parameters.AddWithValue("$back", note.Backside);
        cmd.Parameters.AddWithValue("$type", (int)note.Type);
        cmd.Parameters.AddWithValue("$notes", note.Notes);
        cmd.ExecuteNonQuery();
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
