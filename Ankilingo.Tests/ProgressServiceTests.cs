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
}
