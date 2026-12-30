namespace Ankilingo.Models.progression;

public sealed record LevelUpStep(
    int Level,
    double StartFraction,
    double EndFraction,
    int? LevelAfterFill);
