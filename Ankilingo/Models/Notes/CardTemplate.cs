using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.Notes;

/// <summary>
///     The templates a note generates its cards from, and what a card of each template shows.
///     A card stores only its note and template index; its sides always come from here, so this
///     is the one place that knows how note sides map to card sides.
/// </summary>
public static class CardTemplate
{
    /// <summary>Asks the note's front and expects its back. Every note has it.</summary>
    public const int Forward = 0;

    /// <summary>Asks the note's back and expects its front. Only <see cref="NoteType.BothDirections" /> notes have it.</summary>
    public const int Reverse = 1;

    private static readonly int[] ForwardOnly = [Forward];
    private static readonly int[] BothDirections = [Forward, Reverse];

    /// <summary>The templates a note of <paramref name="type" /> generates cards for, in template order.</summary>
    public static IReadOnlyList<int> For(NoteType type) =>
        type == NoteType.BothDirections ? BothDirections : ForwardOnly;

    public static bool Supports(NoteType type, int templateIdx) =>
        For(type).Contains(templateIdx);

    /// <summary>The sides a card of <paramref name="templateIdx" /> shows for a note's sides.</summary>
    public static (string Frontside, string Backside) Render(int templateIdx, string noteFrontside, string noteBackside) =>
        templateIdx switch
        {
            Forward => (noteFrontside, noteBackside),
            Reverse => (noteBackside, noteFrontside),
            _ => throw new ArgumentOutOfRangeException(nameof(templateIdx), templateIdx, "Unknown card template.")
        };
}
