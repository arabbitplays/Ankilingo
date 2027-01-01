using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Cards;

/// <summary>
///     Cards as seen by the logged-in account: shared content combined with that account's
///     learning progress. Writing a card stores its note, template and the account's progress;
///     its sides and notes always come from its note, so edit the note to change them.
/// </summary>
public interface ICardStore
{
    Card? Read(Guid id);

    /// <summary>
    ///     Whether the logged-in account has stored progress for the card. A card it never
    ///     studied is still returned by <see cref="Read" />, with untouched progress.
    /// </summary>
    bool HasProgress(Guid id);

    /// <summary>The cards with the given ids that exist, in no particular order.</summary>
    IReadOnlyList<Card> ReadMany(IReadOnlyCollection<Guid> ids);

    IReadOnlyList<Card> ReadAllFromDeck(Guid deckId);
    IReadOnlyList<Card> ReadAllFromNote(Guid noteId);
    void Upsert(Card card);
    void Delete(Guid id);
}
