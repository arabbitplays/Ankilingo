using System.Collections.Generic;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Tests;

public class StandardModeRunnerTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void AnswerCard_WithShortInterval_PutsCardBackIntoSortedLearningQueueAndPersists()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        var review = MakeCard(ProgressState.BACKLOG, 0, Start);
        var untouched = MakeCard(ProgressState.UNTOUCHED, 0, Start);
        var session = new StandardModeSession([review], [untouched]);
        var runner = new StandardModeRunner(session, progressService, cardService, clock);

        Card picked = runner.PickNewCard()!;
        Assert.That(picked.Id, Is.EqualTo(review.Id));

        // RESET from BACKLOG 0 -> BACKLOG 0 (10 min), KEEP -> BACKLOG 1 (15 min)
        runner.AnswerCard(picked, ProgressUpdate.RESET);

        Assert.That(session.LearningCount, Is.EqualTo(1));
        Assert.That(session.LearningQueue[0].Id, Is.EqualTo(review.Id));
        Assert.That(session.LearningQueue[0].DueUtc, Is.EqualTo(Start.AddMinutes(10)));
        Assert.That(stores.Cards[review.Id].Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 0)));
        Assert.That(stores.Cards[review.Id].DueUtc, Is.EqualTo(Start.AddMinutes(10)));
        Assert.That(runner.CompletedCards, Is.EqualTo(0));

        clock.Advance(TimeSpan.FromMinutes(10));
        Card dueAgain = runner.PickNewCard()!;
        Assert.That(dueAgain.Id, Is.EqualTo(review.Id));

        runner.AnswerCard(dueAgain, ProgressUpdate.KEEP);
        Assert.That(session.LearningQueue[0].DueUtc, Is.EqualTo(clock.GetUtcNow().AddMinutes(15)));
    }

    [Test]
    public void LearningQueue_IsSortedByDueTime()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        var first = MakeCard(ProgressState.BACKLOG, 0, Start);
        var second = MakeCard(ProgressState.BACKLOG, 0, Start);
        var session = new StandardModeSession([first, second], []);
        var runner = new StandardModeRunner(session, progressService, cardService, clock);

        // 15 min first, then 10 min
        runner.AnswerCard(runner.PickNewCard()!, ProgressUpdate.KEEP);
        runner.AnswerCard(runner.PickNewCard()!, ProgressUpdate.RESET);

        Assert.That(session.LearningQueue[0].Id, Is.EqualTo(second.Id));
        Assert.That(session.LearningQueue[0].DueUtc, Is.EqualTo(Start.AddMinutes(10)));
        Assert.That(session.LearningQueue[1].Id, Is.EqualTo(first.Id));
        Assert.That(session.LearningQueue[1].DueUtc, Is.EqualTo(Start.AddMinutes(15)));

        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.That(runner.PickNewCard()!.Id, Is.EqualTo(second.Id));
    }

    [Test]
    public void AnswerCard_WithLongInterval_RemovesCardFromSessionAndCountsCorrectAnswer()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        var review = MakeCard(ProgressState.BACKLOG, 3, Start);
        var session = new StandardModeSession([review], []);
        var runner = new StandardModeRunner(session, progressService, cardService, clock);

        Card picked = runner.PickNewCard()!;
        runner.AnswerCard(picked, ProgressUpdate.INCREASE);

        Assert.That(session.LearningCount, Is.EqualTo(0));
        Assert.That(runner.CompletedCards, Is.EqualTo(1));
        Assert.That(stores.Cards[review.Id].DueUtc, Is.GreaterThan(Start.AddDays(1)));
        Assert.That(runner.IsFinished(), Is.True);
        Assert.Throws<InvalidOperationException>(() => runner.PickNewCard());
    }

    [Test]
    public void AnswerCard_ResetIncrementsPersistedCardLapsesOnlyForReset()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);
        var review = MakeCard(ProgressState.BACKLOG, 0, Start, lapses: 2);
        var session = new StandardModeSession([review], []);
        var runner = new StandardModeRunner(session, progressService, cardService, clock);

        Card picked = runner.PickNewCard()!;
        runner.AnswerCard(picked, ProgressUpdate.KEEP);

        Assert.That(stores.Cards[review.Id].Lapses, Is.EqualTo(2));
        Assert.That(runner.Lapses, Is.Zero);

        Card pickedAgain = runner.PickNewCard()!;
        Assert.That(pickedAgain.Lapses, Is.EqualTo(2));
        runner.AnswerCard(pickedAgain, ProgressUpdate.RESET);

        Assert.That(stores.Cards[review.Id].Lapses, Is.EqualTo(3));
        Assert.That(runner.Lapses, Is.EqualTo(1));

        Card pickedThirdTime = runner.PickNewCard()!;
        Assert.That(pickedThirdTime.Lapses, Is.EqualTo(3));
        runner.AnswerCard(pickedThirdTime, ProgressUpdate.RESET);

        Assert.That(stores.Cards[review.Id].Lapses, Is.EqualTo(4));
        Assert.That(runner.Lapses, Is.EqualTo(2));
    }

    [Test]
    public void PickNewCard_DueLearningCardHasPriority()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        var review = MakeCard(ProgressState.BACKLOG, 0, Start);
        var session = new StandardModeSession([review], []);
        var runner = new StandardModeRunner(session, progressService, cardService, clock);

        Card learning = runner.PickNewCard()!;
        runner.AnswerCard(learning, ProgressUpdate.RESET);
        clock.Advance(TimeSpan.FromMinutes(10));

        Assert.That(runner.PickNewCard()!.Id, Is.EqualTo(learning.Id));
    }

    [Test]
    public void PickNewCard_IntroducesUntouchedCardsEveryNOverMOverTwoCorrectAnswers()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        // N = 4 review, M = 2 untouched => N / M / 2 = 1 correct answer per new card
        var reviews = new List<Card>
        {
            MakeCard(ProgressState.BACKLOG, 3, Start),
            MakeCard(ProgressState.BACKLOG, 3, Start),
            MakeCard(ProgressState.BACKLOG, 3, Start),
            MakeCard(ProgressState.BACKLOG, 3, Start),
        };
        var untouched = new List<Card>
        {
            MakeCard(ProgressState.UNTOUCHED, 0, Start),
            MakeCard(ProgressState.UNTOUCHED, 0, Start),
        };
        var session = new StandardModeSession(reviews, untouched);
        var runner = new StandardModeRunner(session, progressService, cardService, clock);

        Assert.That(runner.PickNewCard()!.Id, Is.EqualTo(reviews[0].Id));
        runner.AnswerCard(reviews[0], ProgressUpdate.INCREASE);

        Assert.That(runner.PickNewCard()!.Id, Is.EqualTo(untouched[0].Id));
        runner.AnswerCard(untouched[0], ProgressUpdate.INCREASE); // 10 min learning step

        Assert.That(runner.PickNewCard()!.Id, Is.EqualTo(reviews[1].Id));
        runner.AnswerCard(reviews[1], ProgressUpdate.INCREASE);

        Assert.That(runner.PickNewCard()!.Id, Is.EqualTo(untouched[1].Id));
        runner.AnswerCard(untouched[1], ProgressUpdate.INCREASE); // 10 min learning step

        Assert.That(runner.PickNewCard()!.Id, Is.EqualTo(reviews[2].Id));
        runner.AnswerCard(reviews[2], ProgressUpdate.INCREASE);

        Assert.That(runner.PickNewCard()!.Id, Is.EqualTo(reviews[3].Id));
        runner.AnswerCard(reviews[3], ProgressUpdate.INCREASE);

        Assert.That(runner.IsFinished(), Is.False);
        // learning cards are not due yet, but are still dequeued as fallback
        Assert.That(runner.PickNewCard().Id, Is.EqualTo(untouched[0].Id));
    }

    [Test]
    public void IsFinished_IsFalseWhileLastCardIsShown()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var runner = new StandardModeRunner(
            new StandardModeSession([MakeCard(ProgressState.BACKLOG, 3, Start)], []),
            new ProgressService(clock),
            new CardService(clock, stores),
            clock);

        Card last = runner.PickNewCard();

        Assert.That(runner.IsFinished(), Is.False);
        runner.AnswerCard(last, ProgressUpdate.INCREASE);
        Assert.That(runner.IsFinished(), Is.True);
    }

    [Test]
    public void RemoveCards_FinishesSessionAndGrantsRewardOnce_WhenLastCardsAreRemoved()
    {
        var clock = new TestTimeProvider(Start);
        var stores = new InMemoryStores();
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(StandardSessionFinished));
        Card answered = MakeCard(ProgressState.BACKLOG, 3, Start);
        Card shown = MakeCard(ProgressState.BACKLOG, 3, Start);
        Card queued = MakeCard(ProgressState.UNTOUCHED, 0, Start);
        int rewards = 0;
        var runner = new StandardModeRunner(
            new StandardModeSession([answered, shown], [queued]),
            new ProgressService(clock),
            new CardService(clock, stores),
            clock,
            onFinish: () => ++rewards * 100,
            eventQueue: queue);

        runner.AnswerCard(runner.PickNewCard(), ProgressUpdate.INCREASE);
        Guid shownId = runner.PickNewCard().Id;
        Guid queuedId = shownId == shown.Id ? queued.Id : shown.Id;

        runner.RemoveCards([queuedId]);
        Assert.That(runner.IsFinished(), Is.False);
        Assert.That(rewards, Is.Zero);

        runner.RemoveCards([shownId]);
        runner.RemoveCards([shownId]);

        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(rewards, Is.EqualTo(1));
        Assert.That(runner.RewardCoinsGranted, Is.EqualTo(100));
        Assert.That(events, Is.EqualTo(new EventMessage[] { new StandardSessionFinished(1, 0) }));
    }

    private static Card MakeCard(ProgressState state, int level, DateTimeOffset dueUtc, int lapses = 0)
    {
        return new Card(Guid.NewGuid(), Guid.NewGuid(), new Progress(state, level), dueUtc, "front", "back", lapses: lapses);
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;

        public TestTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
