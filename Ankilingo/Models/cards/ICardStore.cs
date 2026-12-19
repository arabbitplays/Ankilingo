using System;
using System.Collections.Generic;

namespace Ankilingo.Models.backlog;

public interface ICardStore
{
    Card? Read(Guid id);
    IReadOnlyList<Card> ReadAll(DateTimeOffset time);
    void Upsert(Card card);
    void Delete(Guid id);
}
