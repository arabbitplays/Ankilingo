using System;
using Ankilingo.Models.Decks;

namespace Ankilingo.Models.Collections;

/// <summary>Stores collection metadata. Decks reference their collection via <see cref="Deck.CollectionId" />.</summary>
public interface ICollectionStore
{
    Collection? Read(Guid id);
    Collection[] ReadAll();
    void Upsert(Collection collection);
    void Delete(Guid id);
}
