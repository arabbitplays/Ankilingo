using System;
using System.Collections.Generic;
using System.Diagnostics;

public class ProgressService
{
    private readonly int _strongIncreaseEntryLevel = 4;
    
    public Progress UpdateProgress(Progress oldProgress, ProgressUpdate update)
    {
        ProgressState newState = oldProgress.State == ProgressState.UNTOUCHED ? ProgressState.NEW : oldProgress.State;
        int newLevel;
        
        switch (update) {
            case ProgressUpdate.RESET:
                newLevel = 0;
                break;
            case ProgressUpdate.KEEP:
                newLevel = Math.Max(1, oldProgress.ProgressLevel);
                break;
            case ProgressUpdate.INCREASE:
                if (oldProgress.State == ProgressState.UNTOUCHED || oldProgress.State == ProgressState.NEW)
                {
                    newState = ProgressState.BACKLOG;
                    newLevel = 0;
                    break;
                }

                newLevel = Math.Max(2, oldProgress.ProgressLevel + 1);
                break;
            case ProgressUpdate.STRONG_INCREASE:
                newState = ProgressState.BACKLOG;
                newLevel = Math.Max(_strongIncreaseEntryLevel, oldProgress.ProgressLevel + 3);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(ProgressUpdate), update, null);
        }

        return new Progress(newState, newLevel);
    }

    public TimeSpan GetRepetitionInterval(Progress progress)
    {
        Debug.Assert(progress.State != ProgressState.UNTOUCHED);
        Debug.Assert(progress.ProgressLevel < 0);
        if (progress.State != ProgressState.NEW)
        {
            Debug.Assert(progress.ProgressLevel < 2);
        }
        
        switch (progress.State)
        {
            case ProgressState.NEW:
                int minuteCount = progress.ProgressLevel == 0 ? 1 : 5;
                return TimeSpan.FromMinutes(minuteCount);
            case ProgressState.BACKLOG:
                if (progress.ProgressLevel < 2)
                {
                minuteCount = progress.ProgressLevel == 0 ? 10 : 15;
                return TimeSpan.FromMinutes(minuteCount);
                }

                int dayCount = Convert.ToInt32(Math.Pow(2, progress.ProgressLevel - 2));
                return TimeSpan.FromDays(dayCount);
            default:
                throw new ArgumentOutOfRangeException(nameof(ProgressState), progress.State, null);
        }
    }

    public Dictionary<ProgressUpdate, TimeSpan> GetTimeSpanOptions(Progress progress)
    {
        var result = new Dictionary<ProgressUpdate, TimeSpan>();
        foreach (var update in Enum.GetValues<ProgressUpdate>())
        {
            Progress updatedProgress = UpdateProgress(progress, update);
            result[update] = GetRepetitionInterval(updatedProgress);
        }

        return result;
    }
}