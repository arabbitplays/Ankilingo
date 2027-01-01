using System;
using Ankilingo.Models.Cards;

namespace Ankilingo.Models.Modes.Hard;

public enum HardModeJob
{
    WriteThreeTimes,
    WriteSentence,
    FindSimilarSoundingWord
}

public enum HardModeAnswer
{
    Correct,
    False
}

public sealed record HardModePrompt(Card Card, HardModeJob Job)
{
    public string JobDescription => HardModeJobText.GetDescription(Job);
}

public static class HardModeJobText
{
    public static string GetDescription(HardModeJob job)
    {
        return job switch
        {
            HardModeJob.WriteThreeTimes => "Write the card 3 times.",
            HardModeJob.WriteSentence => "Write a sentence with the card.",
            HardModeJob.FindSimilarSoundingWord =>
                "Find a similar sounding word in another language and picture both in your head.",
            _ => throw new ArgumentOutOfRangeException(nameof(job), job, "Unknown hard mode job.")
        };
    }
}
