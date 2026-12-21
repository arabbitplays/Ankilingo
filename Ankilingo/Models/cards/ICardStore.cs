using System;
using System.Collections.Generic;

namespace Ankilingo.Models.backlog;

public interface ICardStore
{
    Card? Read(Guid id);
    IReadOnlyList<Card> ReadAllDueBefore(DateTimeOffset time);
    IReadOnlyList<Card> ReadAllFromDeck(Guid deckId);
    void Upsert(Card card);
    void Delete(Guid id);
}
