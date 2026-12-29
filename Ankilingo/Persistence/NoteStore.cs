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
                              Type INTEGER NOT NULL DEFAULT 0,
                              Notes TEXT NOT NULL DEFAULT ''
                          );
                          """;
        cmd.ExecuteNonQuery();
        EnsureColumn(conn, "Type", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(conn, "Notes", "TEXT NOT NULL DEFAULT ''");
    }

    private static void EnsureColumn(SqliteConnection conn, string name, string definition)
    {
        using var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Notes') WHERE name = $name;";
        check.Parameters.AddWithValue("$name", name);
        if (Convert.ToInt32(check.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) != 0)
        {
            return;
        }

        using var alter = conn.CreateCommand();
        alter.CommandText = $"ALTER TABLE Notes ADD COLUMN {name} {definition};";
        alter.ExecuteNonQuery();
    }

    public Note? Read(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Front, Back, Type, Notes FROM Notes WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var noteId = Guid.Parse(reader.GetString(0));
        var front = reader.GetString(1);
        var back = reader.GetString(2);
        return new Note(noteId, front, back, (NoteType)reader.GetInt32(3), reader.GetString(4));
    }

    public void Upsert(Note note)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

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
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Notes WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }
}
