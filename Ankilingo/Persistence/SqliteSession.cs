using System;
using Microsoft.Data.Sqlite;

namespace Ankilingo.Persistence;

/// <summary>
///     A connection handed out by <see cref="SqliteDatabase.Open" />. Inside a unit of work it is
///     the unit's shared connection, and its commands are enlisted in the unit's transaction.
/// </summary>
public sealed class SqliteSession : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly bool _ownsConnection;
    private readonly SqliteTransaction? _transaction;

    internal SqliteSession(SqliteConnection connection, SqliteTransaction? transaction, bool ownsConnection)
    {
        _connection = connection;
        _transaction = transaction;
        _ownsConnection = ownsConnection;
    }

    public SqliteCommand CreateCommand()
    {
        SqliteCommand cmd = _connection.CreateCommand();
        cmd.Transaction = _transaction;
        return cmd;
    }

    /// <summary>A session on the same connection and transaction that leaves the connection open when disposed.</summary>
    internal SqliteSession Share() => new(_connection, _transaction, ownsConnection: false);

    public void Dispose()
    {
        if (_ownsConnection)
            _connection.Dispose();
    }
}
