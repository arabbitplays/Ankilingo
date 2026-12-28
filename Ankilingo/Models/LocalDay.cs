using System;

namespace Ankilingo.Models;

/// <summary>Defines the app's local calendar day, which starts at 03:00.</summary>
public static class LocalDay
{
    public const int StartHour = 3;

    /// <summary>Returns the local app date for a local timestamp.</summary>
    public static DateOnly GetDate(DateTimeOffset localTimestamp)
    {
        return DateOnly.FromDateTime((localTimestamp - TimeSpan.FromHours(StartHour)).DateTime);
    }

    /// <summary>Returns the UTC instant at which this local app day ends.</summary>
    public static DateTimeOffset GetEndUtc(DateTimeOffset localTimestamp, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        DateOnly nextDay = GetDate(localTimestamp).AddDays(1);
        return GetStartUtc(nextDay, timeZone);
    }

    public static DateTimeOffset GetStartUtc(DateOnly localDay, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        DateTime localStart = localDay.ToDateTime(new TimeOnly(StartHour, 0), DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localStart, timeZone), TimeSpan.Zero);
    }
}
