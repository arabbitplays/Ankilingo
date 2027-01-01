using System;
using System.Collections.Generic;

namespace Ankilingo.Models.cards;

/// <summary>
///     Cards as seen by the logged-in account: shared content combined with that account's
///     learning progress. Writing a card stores its content and the account's progress.
/// </summary>
public interface ICardStore
{
    Card? Read(Guid id);
    IReadOnlyList<Card> ReadAllDueBefore(DateTimeOffset time);
    IReadOnlyList<Card> ReadAllFromDeck(Guid deckId);
    IReadOnlyList<Card> ReadAllFromNote(Guid noteId);
    void Upsert(Card card);
    void Delete(Guid id);
}
