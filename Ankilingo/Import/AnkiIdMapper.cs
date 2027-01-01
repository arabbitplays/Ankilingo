using System;
using System.Collections.Generic;

namespace Ankilingo.Import;

public class AnkiIdMapper : IImportIdMap
{
    private readonly IAnkiIdStore _ankiIdStore;
    private readonly Dictionary<string, Guid> _pending = new();
    private Dictionary<string, Guid>? _idMap;

    public AnkiIdMapper(IAnkiIdStore ankiIdStore)
    {
        _ankiIdStore = ankiIdStore;
    }

    public Guid? GetGuid(string ankiId)
    {
        _idMap ??= _ankiIdStore.ReadAll();
        return _idMap.TryGetValue(ankiId, out Guid guid) ? guid : null;
    }

    public void Add(string ankiId, Guid guid)
    {
        _idMap ??= _ankiIdStore.ReadAll();
        if (_idMap.ContainsKey(ankiId))
        {
            return;
        }

        _idMap[ankiId] = guid;
        _pending[ankiId] = guid;
    }

    public void Commit()
    {
        foreach (var (ankiId, guid) in _pending)
        {
            _ankiIdStore.Add(ankiId, guid);
        }

        _pending.Clear();
    }

    public void DiscardPending()
    {
        if (_idMap is not null)
        {
            foreach (string ankiId in _pending.Keys)
            {
                _idMap.Remove(ankiId);
            }
        }

        _pending.Clear();
    }
}
