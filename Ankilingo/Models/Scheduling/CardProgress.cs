using System;
using Ankilingo.Models.Cards;

namespace Ankilingo.Models.Scheduling;

/// <summary>Account-specific learning progress for a card.</summary>
public sealed record CardProgress(
    Guid CardId,
    Guid AccountId,
    Progress Progress,
    DateTimeOffset DueUtc,
    int Lapses = 0)
{
    public static CardProgress FromCard(Card card, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(card);
        return new CardProgress(card.Id, accountId, card.Progress, card.DueUtc, card.Lapses);
    }

    /// <summary>Progress of a card the account has not studied yet: untouched and always due.</summary>
    public static CardProgress NotStudied(Guid cardId, Guid accountId) =>
        new(cardId, accountId, Progress.Create(), DateTimeOffset.MinValue);
}
