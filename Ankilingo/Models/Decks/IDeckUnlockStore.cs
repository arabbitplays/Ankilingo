using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Decks;

/// <summary>Stores which decks each account has unlocked. Decks without an entry are locked.</summary>
public interface IDeckUnlockStore
{
    IReadOnlySet<Guid> ReadUnlockedDeckIds(Guid accountId);
    void SetUnlocked(Guid accountId, Guid deckId, bool unlocked);
}
