using System;
using System.Collections.Generic;
using Ankilingo.Models.Collections;

namespace Ankilingo.Import;

public class AnkiIdMapper : IImportIdMap
{
    private readonly IAnkiIdStore _ankiIdStore;
    private readonly Dictionary<string, Guid> _pending = new();
    private Guid _collectionId = Collection.DefaultId;
    private Dictionary<string, Guid>? _idMap;

    public AnkiIdMapper(IAnkiIdStore ankiIdStore)
    {
        _ankiIdStore = ankiIdStore;
    }

    /// <summary>
    ///     Maps ids within <paramref name="collectionId" /> from now on. Switching to another
    ///     collection discards mappings that were not committed yet.
    /// </summary>
    public void UseCollection(Guid collectionId)
    {
        if (collectionId == Guid.Empty)
            throw new ArgumentException("Collection id cannot be empty.", nameof(collectionId));
        if (collectionId == _collectionId)
            return;

        _pending.Clear();
        _idMap = null;
        _collectionId = collectionId;
    }

    public Guid? GetGuid(string ankiId)
    {
        _idMap ??= _ankiIdStore.ReadAll(_collectionId);
        return _idMap.TryGetValue(ankiId, out Guid guid) ? guid : null;
    }

    public void Add(string ankiId, Guid guid)
    {
        _idMap ??= _ankiIdStore.ReadAll(_collectionId);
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
            _ankiIdStore.Add(_collectionId, ankiId, guid);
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
