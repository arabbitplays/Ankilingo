using System;
using NUnit.Framework;

namespace Ankilingo.Tests;

public class IntervalHelperTests
{
    [Test]
    public void Format_ForUntouchedCard_HasNoInterval()
    {
        Assert.That(IntervalHelper.Format(Progress.Create()), Is.EqualTo("—"));
    }

    [TestCase(ProgressState.NEW, 0, "1 min")]
    [TestCase(ProgressState.NEW, 1, "5 min")]
    [TestCase(ProgressState.BACKLOG, 0, "10 min")]
    [TestCase(ProgressState.BACKLOG, 1, "15 min")]
    [TestCase(ProgressState.BACKLOG, 2, "1 d")]
    [TestCase(ProgressState.BACKLOG, 3, "2 d")]
    [TestCase(ProgressState.BACKLOG, 7, "1 m")]
    [TestCase(ProgressState.BACKLOG, 8, "2 m")]
    [TestCase(ProgressState.BACKLOG, 12, "3 y")]
    public void Format_UsesFittingUnit(ProgressState state, int level, string expected)
    {
        var progress = new Progress(state, level);

        Assert.That(IntervalHelper.Format(progress, new ProgressService()), Is.EqualTo(expected));
    }

    [TestCase(0, "0 min")]
    [TestCase(30, "1 min")]
    [TestCase(90, "2 min")]
    [TestCase(86400, "1 d")]
    [TestCase(2592000, "1 m")]
    [TestCase(31536000, "1 y")]
    public void Format_ForTimeSpan_UsesFittingUnit(double seconds, string expected)
    {
        Assert.That(IntervalHelper.Format(TimeSpan.FromSeconds(seconds)), Is.EqualTo(expected));
    }

    [Test]
    public void Format_ForNegativeTimeSpan_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IntervalHelper.Format(TimeSpan.FromMinutes(-1)));
    }
}
