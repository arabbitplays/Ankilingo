using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Scheduling;

/// <summary>Stores account-specific card progress keyed by card and account.</summary>
public interface ICardProgressStore
{
    CardProgress? Read(Guid cardId, Guid accountId);
    IReadOnlyList<CardProgress> ReadMany(Guid accountId, IReadOnlyCollection<Guid> cardIds);
    IReadOnlyList<CardProgress> ReadAll(Guid accountId);
    void Upsert(CardProgress progress);
    void Delete(Guid cardId, Guid accountId);
}
