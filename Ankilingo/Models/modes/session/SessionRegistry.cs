using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.session;

/// <summary>
///     Central registry of mode services participating in session synchronization.
///     The <see cref="SessionUpdater" /> consumes a snapshot of this registry for each
///     persisted domain event.
/// </summary>
public sealed class SessionRegistry
{
    private readonly object _gate = new();
    private readonly List<ISessionSynchronizer> _synchronizers = [];

    public void Register(ISessionSynchronizer synchronizer)
    {
        ArgumentNullException.ThrowIfNull(synchronizer);
        lock (_gate)
        {
            if (!_synchronizers.Contains(synchronizer))
                _synchronizers.Add(synchronizer);
        }
    }

    public void Unregister(ISessionSynchronizer synchronizer)
    {
        ArgumentNullException.ThrowIfNull(synchronizer);
        lock (_gate)
        {
            _synchronizers.Remove(synchronizer);
        }
    }

    public IReadOnlyList<ISessionSynchronizer> Snapshot()
    {
        lock (_gate)
        {
            return _synchronizers.ToArray();
        }
    }
}
