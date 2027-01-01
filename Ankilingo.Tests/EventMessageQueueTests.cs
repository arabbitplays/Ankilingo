using System.Collections.Generic;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Modes.Matching;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Tests;

public class EventMessageQueueTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void Queue_DirectsOnlySubscribedMessageTypesToConsumer()
    {
        var queue = new EventMessageQueue();
        var standardReceived = new List<EventMessage>();
        var allReceived = new List<EventMessage>();
        queue.Subscribe(standardReceived.Add, typeof(StandardSessionFinished));
        queue.Subscribe(allReceived.Add);

        var standard = new StandardSessionFinished(3, 1);
        var matching = new MatchingSessionFinished(5, 2);
        queue.Publish(standard);
        queue.Publish(matching);

        Assert.That(standardReceived, Is.EqualTo(new EventMessage[] { standard }));
        Assert.That(allReceived, Is.EqualTo(new EventMessage[] { standard, matching }));
    }

    [Test]
    public void Queue_TypedSubscriptionReceivesOnlyThatMessageType()
    {
        var queue = new EventMessageQueue();
        var received = new List<StandardSessionFinished>();
        queue.Subscribe<StandardSessionFinished>(received.Add);

        var standard = new StandardSessionFinished(3, 1);
        queue.Publish(new MatchingSessionFinished(5, 2));
        queue.Publish(standard);

        Assert.That(received, Is.EqualTo(new[] { standard }));
    }

    [Test]
    public void Queue_SupportsMultipleConsumers()
    {
        var queue = new EventMessageQueue();
        var first = new List<EventMessage>();
        var second = new List<EventMessage>();
        queue.Subscribe(first.Add);
        queue.Subscribe(second.Add);

        var message = new MatchingSessionFinished(4, 0);
        queue.Subscribe(first.Add, typeof(StandardSessionFinished));
        queue.Publish(message);

        Assert.That(first, Is.EqualTo(new EventMessage[] { message }));
        Assert.That(second, Is.EqualTo(new EventMessage[] { message }));
    }

    [Test]
    public void Queue_RejectsTypesThatDoNotImplementEventMessage()
    {
        var queue = new EventMessageQueue();

        Assert.Throws<ArgumentException>(() => queue.Subscribe(_ => { }, typeof(string)));
    }

    [Test]
    public void SessionRunner_PublishesStandardSessionFinishedWithLearnedCardsAndLapses()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(StandardSessionFinished));

        var card = new Card(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Progress(ProgressState.BACKLOG, 0),
            Start,
            "front",
            "back");
        var session = new StandardModeSession([card], []);
        var runner = new StandardModeRunner(session, progressService, cardService, clock, eventQueue: queue);

        runner.AnswerCard(runner.PickNewCard()!, ProgressUpdate.RESET);
        Assert.That(events, Is.Empty);
        Assert.That(runner.Lapses, Is.EqualTo(1));

        clock.Advance(TimeSpan.FromMinutes(10));
        runner.AnswerCard(runner.PickNewCard()!, ProgressUpdate.INCREASE);

        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0], Is.EqualTo(new StandardSessionFinished(1, 1)));
    }

    [Test]
    public void MatchingRunner_PublishesMatchingSessionFinishedWithMatchedCardsAndMistakes()
    {
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(MatchingSessionFinished));

        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        var session = new MatchingSession(
            [
                new MatchingPair(firstId, "A", "1"),
                new MatchingPair(secondId, "B", "2"),
            ],
            TimeSpan.FromMinutes(1),
            new TestTimeProvider(Start),
            new Random(1),
            visiblePairCount: 2);
        var runner = new MatchingRunner(session, queue);

        runner.Match(firstId, secondId);
        Assert.That(events, Is.Empty);

        runner.Match(firstId, firstId);
        Assert.That(runner.CurrentStreak, Is.EqualTo(1));
        runner.Match(secondId, secondId);
        Assert.That(runner.CurrentStreak, Is.EqualTo(2));

        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0], Is.EqualTo(new MatchingSessionFinished(2, 1, 2, 2)));
    }

    [Test]
    public void MatchingRunner_CurrentStreakResetsOnWrongMatchAndIsPublishedOnFinish()
    {
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(MatchingSessionFinished));

        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        Guid thirdId = Guid.NewGuid();
        var session = new MatchingSession(
            [
                new MatchingPair(firstId, "A", "1"),
                new MatchingPair(secondId, "B", "2"),
                new MatchingPair(thirdId, "C", "3"),
            ],
            TimeSpan.FromMinutes(1),
            new TestTimeProvider(Start),
            new Random(1),
            visiblePairCount: 3);
        var runner = new MatchingRunner(session, queue);

        runner.Match(firstId, firstId);
        Assert.That(runner.CurrentStreak, Is.EqualTo(1));

        runner.Match(secondId, thirdId);
        Assert.That(runner.CurrentStreak, Is.Zero);
        Assert.That(runner.Mistakes, Is.EqualTo(1));

        runner.Match(secondId, secondId);
        Assert.That(runner.CurrentStreak, Is.EqualTo(1));
        runner.Match(thirdId, thirdId);
        Assert.That(runner.CurrentStreak, Is.EqualTo(2));

        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0], Is.EqualTo(new MatchingSessionFinished(3, 1, 2, 2)));
    }

    [Test]
    public void MatchingRunner_PublishesCurrentStreakWhenTimedOut()
    {
        var clock = new TestTimeProvider(Start);
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(MatchingSessionFinished));

        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        var session = new MatchingSession(
            [
                new MatchingPair(firstId, "A", "1"),
                new MatchingPair(secondId, "B", "2"),
            ],
            TimeSpan.FromMinutes(1),
            clock,
            new Random(1),
            visiblePairCount: 2);
        var runner = new MatchingRunner(session, queue);

        runner.Match(firstId, firstId);
        Assert.That(runner.CurrentStreak, Is.EqualTo(1));
        Assert.That(events, Is.Empty);

        clock.Advance(TimeSpan.FromMinutes(2));

        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0], Is.EqualTo(new MatchingSessionFinished(1, 0, 1, 1)));
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;

        public TestTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
