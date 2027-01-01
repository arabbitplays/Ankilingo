using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Progression;

/// <summary>Builds ordered fill/reveal animation steps across any number of level thresholds.</summary>
public static class LevelUpSequencePlanner
{
    public static IReadOnlyList<LevelUpStep> Plan(long previousXp, long newXp)
    {
        long startXp = previousXp < 0 ? 0 : previousXp;
        long endXp = newXp < startXp ? startXp : newXp;

        int startLevel = LevelProgression.GetLevel(startXp);
        int endLevel = LevelProgression.GetLevel(endXp);

        var steps = new List<LevelUpStep>();
        for (int level = startLevel; level <= endLevel; level++)
        {
            long levelStart = LevelProgression.TotalXpForLevel(level);
            long need = LevelProgression.NeedForLevel(level);
            long levelEnd = levelStart + need;

            long segStart = Math.Max(startXp, levelStart);
            long segEnd = Math.Min(endXp, levelEnd);

            double startFraction = need <= 0 ? 0d : Math.Clamp((double)(segStart - levelStart) / need, 0d, 1d);
            double endFraction = need <= 0 ? 0d : Math.Clamp((double)(segEnd - levelStart) / need, 0d, 1d);

            int? levelAfterFill = segEnd >= levelEnd && level < endLevel
                ? level + 1
                : null;

            // Handle exact landing on a threshold (e.g. endXp == levelEnd for a multi-step jump).
            if (level < endLevel && segEnd >= levelEnd)
            {
                steps.Add(new LevelUpStep(level, startFraction, 1d, level + 1));
            }
            else
            {
                steps.Add(new LevelUpStep(level, startFraction, endFraction, levelAfterFill));
            }
        }

        return steps;
    }
}
