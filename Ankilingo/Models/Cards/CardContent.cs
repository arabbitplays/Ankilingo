using System;

namespace Ankilingo.Models.Cards;

/// <summary>
///     What a card shows, shared by every account. Each account's learning progress on it is
///     stored separately as <see cref="Scheduling.CardProgress" />.
/// </summary>
public sealed record CardContent(
    Guid Id,
    Guid NoteId,
    string Frontside,
    string Backside,
    int TemplateIdx,
    string Notes)
{
    public static CardContent FromCard(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return new CardContent(card.Id, card.NoteId, card.Frontside, card.Backside, card.TemplateIdx, card.Notes);
    }
}
