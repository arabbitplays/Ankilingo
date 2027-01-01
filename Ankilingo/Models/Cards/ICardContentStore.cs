using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Cards;

/// <summary>
///     Stores the account-independent content of cards. Use the account-scoped
///     <see cref="ICardStore" /> for cards combined with the logged-in account's progress.
/// </summary>
public interface ICardContentStore
{
    CardContent? Read(Guid id);

    /// <summary>The cards with the given ids that exist, in no particular order.</summary>
    IReadOnlyList<CardContent> ReadMany(IReadOnlyCollection<Guid> ids);
    IReadOnlyList<CardContent> ReadAllFromDeck(Guid deckId);
    IReadOnlyList<CardContent> ReadAllFromNote(Guid noteId);
    void Upsert(CardContent card);
    void Delete(Guid id);
}
