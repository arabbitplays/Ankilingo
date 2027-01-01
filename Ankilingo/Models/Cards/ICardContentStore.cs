using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Cards;

/// <summary>
///     Stores the account-independent content of cards. Cards read from here carry no learning
///     progress; use the account-scoped <see cref="ICardStore" /> for cards with progress.
/// </summary>
public interface ICardContentStore
{
    Card? Read(Guid id);
    IReadOnlyList<Card> ReadAll();
    IReadOnlyList<Card> ReadAllFromDeck(Guid deckId);
    IReadOnlyList<Card> ReadAllFromNote(Guid noteId);
    void Upsert(Card card);
    void Delete(Guid id);
}
