using System;

namespace Ankilingo.Models.Collections;

/// <summary>Stores the collection each account last switched to.</summary>
public interface ISelectedCollectionStore
{
    /// <summary>The account's selected collection, or null when it never chose one or it was deleted.</summary>
    Guid? Read(Guid accountId);

    void Save(Guid accountId, Guid collectionId);
}
