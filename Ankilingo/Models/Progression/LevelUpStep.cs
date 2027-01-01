namespace Ankilingo.Models.Progression;

public sealed record LevelUpStep(
    int Level,
    double StartFraction,
    double EndFraction,
    int? LevelAfterFill);
