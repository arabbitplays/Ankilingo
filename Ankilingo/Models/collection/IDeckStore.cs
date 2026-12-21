using System;
using Ankilingo.Models.decks;

namespace Ankilingo.Models.collection;

public interface IDeckStore
{
    Deck[] ReadAll();
    void Upsert(Deck deck);
    void Delete(Guid id);
}
