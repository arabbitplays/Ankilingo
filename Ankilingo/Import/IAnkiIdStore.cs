using System;
using System.Collections.Generic;

namespace Ankilingo.Import;

/// <summary>
///     Maps Anki ids to the ids they were imported as, per collection, so the same package
///     imported into two collections creates separate decks, notes and cards in each.
/// </summary>
public interface IAnkiIdStore
{
    Dictionary<string, Guid> ReadAll(Guid collectionId);
    void Add(Guid collectionId, string ankiId, Guid guid);
}
