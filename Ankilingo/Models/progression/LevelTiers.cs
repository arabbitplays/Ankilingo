using System;
using Avalonia.Media;

namespace Ankilingo.Models.progression;

/// <summary>Centralized tier colors and border asset URIs for levels 1..200+ (20 tiers).</summary>
public static class LevelTiers
{
    public static readonly string[] HexColors =
    [
        "#A66D42", // Tier  1 (  1- 10): Wood
        "#9C7A54", // Tier  2 ( 11- 20): Rope & Timber
        "#C87549", // Tier  3 ( 21- 30): Copper
        "#B08A54", // Tier  4 ( 31- 40): Bronze
        "#7A828C", // Tier  5 ( 41- 50): Forged Iron
        "#9AA8B8", // Tier  6 ( 51- 60): Steel
        "#BDD0E4", // Tier  7 ( 61- 70): Silver
        "#C4B482", // Tier  8 ( 71- 80): Ornate Electrum
        "#F5B82E", // Tier  9 ( 81- 90): Royal Gold
        "#59A86A", // Tier 10 ( 91-100): Jade & Vine
        "#48C76E", // Tier 11 (101-110): Emerald Forest
        "#43C4C7", // Tier 12 (111-120): Oceanic Tide
        "#38BDF8", // Tier 13 (121-130): Arcane Blue
        "#9F63F5", // Tier 14 (131-140): Shadow Amethyst
        "#F97316", // Tier 15 (141-150): Molten Magma
        "#DC4C3E", // Tier 16 (151-160): Dragon Scale
        "#5E8DF7", // Tier 17 (161-170): Stellar Comet
        "#E6EEF8", // Tier 18 (171-180): Angelic Winged
        "#A855F7", // Tier 19 (181-190): Void Mythic
        "#FACC15", // Tier 20 (191-200+): Godlike Ascended
    ];

    public static readonly string[] BorderAssetUris =
    [
        "avares://Ankilingo/Assets/AccountBorders/account_border_1.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_2.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_3.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_4.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_5.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_6.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_7.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_8.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_9.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_10.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_11.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_12.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_13.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_14.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_15.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_16.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_17.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_18.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_19.png",
        "avares://Ankilingo/Assets/AccountBorders/account_border_20.png",
    ];

    public static string GetHexColor(int level) => HexColors[LevelProgression.GetTierIndex(level)];

    public static Color GetColor(int level) => Color.Parse(GetHexColor(level));

    public static IBrush GetBrush(int level) => new SolidColorBrush(GetColor(level));

    public static Uri GetBorderAssetUri(int level) => new(BorderAssetUris[LevelProgression.GetTierIndex(level)]);
}
