using System;
using System.Collections.Generic;

public class ProgressService
{
    private const int StrongIncreaseEntryLevel = 4;
    private const float IntervalPowerBase = 1.3f;

    private static readonly TimeSpan[] NewRepetitionIntervals =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
    ];

    private static readonly TimeSpan[] BacklogRepetitionIntervals =
    [
        TimeSpan.FromMinutes(10),
        TimeSpan.FromMinutes(15),
    ];

    private readonly TimeProvider _timeProvider;

    public ProgressService() : this(TimeProvider.System)
    {
    }

    public ProgressService(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public Progress UpdateProgress(Progress oldProgress, ProgressUpdate update)
    {
        ProgressState newState = oldProgress.State == ProgressState.UNTOUCHED
            ? ProgressState.NEW
            : oldProgress.State;

        int newLevel;
        switch (update)
        {
            case ProgressUpdate.RESET:
                newLevel = 0;
                break;
            case ProgressUpdate.KEEP:
                newLevel = Math.Max(1, oldProgress.ProgressLevel);
                break;
            case ProgressUpdate.INCREASE:
                if (oldProgress.State is ProgressState.UNTOUCHED or ProgressState.NEW)
                {
                    newState = ProgressState.BACKLOG;
                    newLevel = 0;
                    break;
                }

                newLevel = Math.Max(2, oldProgress.ProgressLevel + 1);
                break;
            case ProgressUpdate.STRONG_INCREASE:
                newState = ProgressState.BACKLOG;
                newLevel = Math.Max(StrongIncreaseEntryLevel, oldProgress.ProgressLevel + 3);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(update), update, null);
        }

        return new Progress(newState, newLevel);
    }

    public TimeSpan GetRepetitionInterval(Progress progress)
    {
        if (progress.State == ProgressState.UNTOUCHED)
        {
            throw new ArgumentOutOfRangeException(
                nameof(progress),
                progress.State,
                "An untouched card has no repetition interval.");
        }

        return GetRepetitionInterval(progress.State, progress.ProgressLevel);
    }

    /// <summary>
    /// Returns the highest level whose repetition interval is not greater than <paramref name="interval"/>.
    /// This is the inverse of <see cref="GetRepetitionInterval(Progress)"/>.
    /// </summary>
    public int CalculateProgressLevelFromInterval(ProgressState state, TimeSpan interval)
    {
        if (interval < TimeSpan.Zero)
        {
            return 0;
        }

        return state switch
        {
            ProgressState.UNTOUCHED => 0,
            ProgressState.NEW => FindLevel(NewRepetitionIntervals, interval, exponential: false),
            ProgressState.BACKLOG => FindLevel(BacklogRepetitionIntervals, interval, exponential: true),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
    }

    public DateTimeOffset GetDueUtc(Progress progress)
    {
        return _timeProvider.GetUtcNow() + GetRepetitionInterval(progress);
    }

    public Dictionary<ProgressUpdate, TimeSpan> GetTimeSpanOptions(Progress progress)
    {
        var result = new Dictionary<ProgressUpdate, TimeSpan>();
        foreach (ProgressUpdate update in Enum.GetValues<ProgressUpdate>())
        {
            Progress updatedProgress = UpdateProgress(progress, update);
            result[update] = GetRepetitionInterval(updatedProgress);
        }

        return result;
    }

    private static TimeSpan GetRepetitionInterval(ProgressState state, int level)
    {
        return state switch
        {
            ProgressState.NEW => GetInterval(NewRepetitionIntervals, level, exponential: false),
            ProgressState.BACKLOG => GetInterval(BacklogRepetitionIntervals, level, exponential: true),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
    }

    private static TimeSpan GetInterval(IReadOnlyList<TimeSpan> intervals, int level, bool exponential)
    {
        if (level < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        if (level < intervals.Count)
        {
            return intervals[level];
        }

        return exponential
            ? GetExponentialInterval(level - intervals.Count)
            : intervals[^1];
    }

    private static TimeSpan GetExponentialInterval(int exponent)
    {
        double days = Math.Pow(IntervalPowerBase, exponent);
        return days >= TimeSpan.MaxValue.TotalDays
            ? TimeSpan.MaxValue
            : TimeSpan.FromDays(days);
    }

    private static int FindLevel(IReadOnlyList<TimeSpan> intervals, TimeSpan interval, bool exponential)
    {
        for (int level = 0; level < intervals.Count; level++)
        {
            if (intervals[level] > interval)
            {
                return Math.Max(0, level - 1);
            }
        }

        if (!exponential)
        {
            return intervals.Count - 1;
        }

        int exponentialLevel = intervals.Count;
        while (true)
        {
            TimeSpan candidate = GetExponentialInterval(exponentialLevel - intervals.Count);
            if (candidate > interval)
            {
                return exponentialLevel - 1;
            }

            if (candidate == TimeSpan.MaxValue)
            {
                return exponentialLevel;
            }

            exponentialLevel++;
        }
    }
}
