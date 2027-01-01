using Ankilingo.Models.Scheduling;

namespace Ankilingo.Tests;

public class ProgressServiceTests
{
    [TestCase(ProgressState.UNTOUCHED, 0, ProgressUpdate.RESET, ProgressState.NEW, 0)]
    [TestCase(ProgressState.UNTOUCHED, 0, ProgressUpdate.KEEP, ProgressState.NEW, 1)]
    [TestCase(ProgressState.UNTOUCHED, 0, ProgressUpdate.INCREASE, ProgressState.BACKLOG, 0)]
    [TestCase(ProgressState.UNTOUCHED, 0, ProgressUpdate.STRONG_INCREASE, ProgressState.BACKLOG, 4)]
    [TestCase(ProgressState.NEW, 0, ProgressUpdate.KEEP, ProgressState.NEW, 1)]
    [TestCase(ProgressState.NEW, 1, ProgressUpdate.KEEP, ProgressState.NEW, 1)]
    [TestCase(ProgressState.NEW, 0, ProgressUpdate.INCREASE, ProgressState.BACKLOG, 0)]
    [TestCase(ProgressState.NEW, 1, ProgressUpdate.STRONG_INCREASE, ProgressState.BACKLOG, 4)]
    [TestCase(ProgressState.BACKLOG, 0, ProgressUpdate.RESET, ProgressState.BACKLOG, 0)]
    [TestCase(ProgressState.BACKLOG, 0, ProgressUpdate.KEEP, ProgressState.BACKLOG, 1)]
    [TestCase(ProgressState.BACKLOG, 0, ProgressUpdate.INCREASE, ProgressState.BACKLOG, 2)]
    [TestCase(ProgressState.BACKLOG, 0, ProgressUpdate.STRONG_INCREASE, ProgressState.BACKLOG, 4)]
    [TestCase(ProgressState.BACKLOG, 1, ProgressUpdate.RESET, ProgressState.BACKLOG, 0)]
    [TestCase(ProgressState.BACKLOG, 1, ProgressUpdate.KEEP, ProgressState.BACKLOG, 1)]
    [TestCase(ProgressState.BACKLOG, 1, ProgressUpdate.INCREASE, ProgressState.BACKLOG, 2)]
    [TestCase(ProgressState.BACKLOG, 1, ProgressUpdate.STRONG_INCREASE, ProgressState.BACKLOG, 4)]
    [TestCase(ProgressState.BACKLOG, 2, ProgressUpdate.RESET, ProgressState.BACKLOG, 0)]
    [TestCase(ProgressState.BACKLOG, 2, ProgressUpdate.KEEP, ProgressState.BACKLOG, 2)]
    [TestCase(ProgressState.BACKLOG, 2, ProgressUpdate.INCREASE, ProgressState.BACKLOG, 3)]
    [TestCase(ProgressState.BACKLOG, 2, ProgressUpdate.STRONG_INCREASE, ProgressState.BACKLOG, 5)]
    public void UpdateProgress_ReturnsExpectedProgress(
        ProgressState startState,
        int startLevel,
        ProgressUpdate update,
        ProgressState expectedState,
        int expectedLevel)
    {
        var service = new ProgressService();
        var start = new Progress(startState, startLevel);

        Progress result = service.UpdateProgress(start, update);

        Assert.That(result, Is.EqualTo(new Progress(expectedState, expectedLevel)));
    }

    [TestCase(ProgressState.NEW, 0)]
    [TestCase(ProgressState.NEW, 1)]
    [TestCase(ProgressState.BACKLOG, 0)]
    [TestCase(ProgressState.BACKLOG, 1)]
    [TestCase(ProgressState.BACKLOG, 2)]
    [TestCase(ProgressState.BACKLOG, 3)]
    [TestCase(ProgressState.BACKLOG, 4)]
    [TestCase(ProgressState.BACKLOG, 10)]
    public void CalculateProgressLevelFromInterval_ReturnsOriginalLevelForExactInterval(
        ProgressState state,
        int level)
    {
        var service = new ProgressService();
        TimeSpan interval = service.GetRepetitionInterval(new Progress(state, level));

        Assert.That(service.CalculateProgressLevelFromInterval(state, interval), Is.EqualTo(level));
    }

    [TestCase(ProgressState.NEW, 0, 0.5)]
    [TestCase(ProgressState.NEW, 1, 6)]
    [TestCase(ProgressState.BACKLOG, 1, 60)]
    [TestCase(ProgressState.BACKLOG, 2, 1600)]
    public void CalculateProgressLevelFromInterval_ReturnsLargestLevelNotExceedingInterval(
        ProgressState state,
        int expectedLevel,
        double intervalMinutes)
    {
        var service = new ProgressService();

        int level = service.CalculateProgressLevelFromInterval(
            state,
            TimeSpan.FromMinutes(intervalMinutes));

        Assert.That(level, Is.EqualTo(expectedLevel));
    }

    [Test]
    public void CalculateProgressLevelFromInterval_ReturnsZeroForNegativeInterval()
    {
        var service = new ProgressService();

        Assert.That(
            service.CalculateProgressLevelFromInterval(ProgressState.BACKLOG, TimeSpan.FromMinutes(-1)),
            Is.Zero);
    }
}
