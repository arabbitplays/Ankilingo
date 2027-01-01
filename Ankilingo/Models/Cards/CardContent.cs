using System;
using Ankilingo.Models.Notes;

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
    /// <summary>The content of the card of <paramref name="templateIdx" /> for its note's sides and notes.</summary>
    public static CardContent FromNote(
        Guid id,
        Guid noteId,
        int templateIdx,
        string noteFrontside,
        string noteBackside,
        string notes)
    {
        (string frontside, string backside) = CardTemplate.Render(templateIdx, noteFrontside, noteBackside);
        return new CardContent(id, noteId, frontside, backside, templateIdx, notes);
    }
}
