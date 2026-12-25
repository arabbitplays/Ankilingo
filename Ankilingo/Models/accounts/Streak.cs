using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.accounts;

public enum CalendarDayKind
{
    Number,
    Flame,
    FrozenFlame,
}

public sealed record Streak
{
    public Streak(DateOnly startDate, int length, IEnumerable<DateOnly>? freezeDays = null)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Streak length cannot be negative.");
        }

        StartDate = startDate;
        Length = length;
        FreezeDays = (freezeDays ?? [])
            .Distinct()
            .OrderBy(day => day)
            .ToArray();
    }

    public static Streak Empty => new(default, 0);

    public DateOnly StartDate { get; }
    public int Length { get; }
    public IReadOnlyList<DateOnly> FreezeDays { get; }

    public static Streak StartOn(DateOnly day) => new(day, 1);

    /// <summary>Returns true when the streak includes <paramref name="day"/>.</summary>
    public bool Covers(DateOnly day)
    {
        if (Length == 0)
        {
            return false;
        }

        return day >= StartDate && day <= EndDate;
    }

    public bool IsFreezeDay(DateOnly day) => FreezeDays.Contains(day);

    public CalendarDayKind GetDayKind(DateOnly day)
    {
        if (IsFreezeDay(day))
        {
            return CalendarDayKind.FrozenFlame;
        }

        return Covers(day) ? CalendarDayKind.Flame : CalendarDayKind.Number;
    }

    public Streak CheckOff(DateOnly day)
    {
        if (Covers(day))
        {
            return this;
        }

        if (Length == 0)
        {
            return StartOn(day);
        }

        return (long)day.DayNumber - StartDate.DayNumber == Length
            ? new Streak(StartDate, Length + 1, FreezeDays)
            : this;
    }

    public Streak Reconcile(DateOnly today, int availableFreezes)
    {
        if (availableFreezes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(availableFreezes));
        }

        if (Length == 0 || Covers(today))
        {
            return this;
        }

        long daysSinceStart = (long)today.DayNumber - StartDate.DayNumber;
        if (daysSinceStart <= Length)
        {
            // The streak is still alive (yesterday was its last day) or today is before it started.
            return this;
        }

        long missedDays = daysSinceStart - Length;
        if (missedDays > availableFreezes)
        {
            // Not enough freezes to save the streak.
            return Empty;
        }

        DateOnly firstMissed = StartDate.AddDays(Length);
        var freezeDays = new List<DateOnly>(FreezeDays.Count + (int)missedDays);
        freezeDays.AddRange(FreezeDays);
        for (int i = 0; i < missedDays; i++)
        {
            freezeDays.Add(firstMissed.AddDays(i));
        }

        // Save the missed days with freezes; the streak ends yesterday, today is still unchecked.
        return new Streak(StartDate, Length + (int)missedDays, freezeDays);
    }

    private DateOnly EndDate
    {
        get
        {
            int maxOffset = DateOnly.MaxValue.DayNumber - StartDate.DayNumber;
            return StartDate.AddDays(Math.Min(Length - 1, maxOffset));
        }
    }

    public bool Equals(Streak? other) =>
        other is not null
        && StartDate == other.StartDate
        && Length == other.Length
        && FreezeDays.SequenceEqual(other.FreezeDays);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(StartDate);
        hash.Add(Length);
        foreach (DateOnly day in FreezeDays)
        {
            hash.Add(day);
        }

        return hash.ToHashCode();
    }
}
