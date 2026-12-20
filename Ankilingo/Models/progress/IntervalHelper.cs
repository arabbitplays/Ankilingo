using System;

/// <summary>
/// Formats the repetition interval of a <see cref="Progress"/> in the largest
/// fitting unit: minutes (min), days (d), months (m) or years (y).
/// </summary>
public static class IntervalHelper
{
    private const double DaysPerMonth = 30;
    private const double DaysPerYear = 365;

    private static readonly ProgressService DefaultProgressService = new();

    public static string Format(Progress progress) => Format(progress, DefaultProgressService);

    public static string Format(Progress progress, ProgressService progressService)
    {
        ArgumentNullException.ThrowIfNull(progressService);

        // An untouched card has not been scheduled yet, so it has no interval.
        if (progress.State == ProgressState.UNTOUCHED)
        {
            return "—";
        }

        return Format(progressService.GetRepetitionInterval(progress));
    }

    public static string Format(TimeSpan interval)
    {
        if (interval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval));
        }

        if (interval == TimeSpan.Zero)
        {
            return "0 min";
        }

        double totalDays = interval.TotalDays;
        if (totalDays < 1)
        {
            return $"{ToWholeNumber(interval.TotalMinutes)} min";
        }

        if (totalDays < DaysPerMonth)
        {
            return $"{ToWholeNumber(totalDays)} d";
        }

        if (totalDays < DaysPerYear)
        {
            return $"{ToWholeNumber(totalDays / DaysPerMonth)} m";
        }

        return $"{ToWholeNumber(totalDays / DaysPerYear)} y";
    }

    private static int ToWholeNumber(double value)
    {
        return (int)Math.Max(1, Math.Round(value, MidpointRounding.AwayFromZero));
    }
}
