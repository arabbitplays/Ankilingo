using System;
using Ankilingo.Models.Cards;

namespace Ankilingo.Models.Modes.Matching;

/// <summary>One card's front- and backside forming a pair to be matched.</summary>
public sealed record MatchingPair(Guid CardId, string Frontside, string Backside)
{
    public static MatchingPair FromCard(Card card)
    {
        return new MatchingPair(card.Id, card.Frontside, card.Backside);
    }
}

/// <summary>A selectable word in one of the two columns of a matching round.</summary>
public sealed record MatchingOption(Guid CardId, string Text);