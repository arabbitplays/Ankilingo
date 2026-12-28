using System;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Models.notes;

public sealed class NoteStore : INoteStore
{
    private readonly string _connectionString;

    public NoteStore(string dbPath)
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
                          CREATE TABLE IF NOT EXISTS Notes (
                              Id TEXT PRIMARY KEY,
                              Front TEXT NOT NULL,
                              Back TEXT NOT NULL,
                              Type INTEGER NOT NULL DEFAULT 0
                          );
                          """;
        cmd.ExecuteNonQuery();
        using var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Notes') WHERE name = 'Type';";
        if (Convert.ToInt32(check.ExecuteScalar()) == 0)
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE Notes ADD COLUMN Type INTEGER NOT NULL DEFAULT 0;";
            alter.ExecuteNonQuery();
        }
    }

    public Note? Read(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Front, Back, Type FROM Notes WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var noteId = Guid.Parse(reader.GetString(0));
        var front = reader.GetString(1);
        var back = reader.GetString(2);
        return new Note(noteId, front, back, (NoteType)reader.GetInt32(3));
    }

    public void Upsert(Note note)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO Notes (Id, Front, Back, Type)
                          VALUES ($id, $front, $back, $type)
                          ON CONFLICT(Id) DO UPDATE SET
                              Front = excluded.Front,
                              Back = excluded.Back,
                              Type = excluded.Type;
                          """;
        cmd.Parameters.AddWithValue("$id", note.Id.ToString());
        cmd.Parameters.AddWithValue("$front", note.Frontside);
        cmd.Parameters.AddWithValue("$back", note.Backside);
        cmd.Parameters.AddWithValue("$type", (int)note.Type);
        cmd.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Notes WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }
}
