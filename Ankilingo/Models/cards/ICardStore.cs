using System;
using System.Collections.Generic;

namespace Ankilingo.Models.cards;

public interface ICardStore
{
    Card? Read(Guid id);
    IReadOnlyList<Card> ReadAllDueBefore(DateTimeOffset time);
    IReadOnlyList<Card> ReadAllFromDeck(Guid deckId);
    IReadOnlyList<Card> ReadAllFromNote(Guid noteId);
    void Upsert(Card card);
    void Delete(Guid id);
}