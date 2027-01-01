using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Cards;

/// <summary>
///     Stores the account-independent part of cards: which note and template each card belongs
///     to. A card's sides and notes are not stored; they are rendered from its note on every read.
///     Use the account-scoped <see cref="ICardStore" /> for cards combined with the logged-in
///     account's progress.
/// </summary>
public interface ICardContentStore
{
    CardContent? Read(Guid id);

    /// <summary>The cards with the given ids that exist, in no particular order.</summary>
    IReadOnlyList<CardContent> ReadMany(IReadOnlyCollection<Guid> ids);
    IReadOnlyList<CardContent> ReadAllFromDeck(Guid deckId);
    IReadOnlyList<CardContent> ReadAllFromNote(Guid noteId);

    /// <summary>Stores the card's note and template. Its note must be stored already.</summary>
    void Upsert(Guid id, Guid noteId, int templateIdx);
    void Delete(Guid id);
}
