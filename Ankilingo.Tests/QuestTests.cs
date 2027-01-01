using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Quests;

namespace Ankilingo.Tests;

public class QuestTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid AccountId = Guid.NewGuid();

    private static AccountContext Account => TestAccounts.Context(AccountId);

    [Test]
    public void Factory_CreatesRepositoryWithAllQuestsAndPicksThreeDistinct()
    {
        var factory = new QuestFactory();
        QuestRepository repository = factory.CreateRepository(new Random(1));

        Assert.That(repository.Quests, Has.Count.GreaterThanOrEqualTo(3));
        Assert.That(repository.Quests.Select(quest => quest.Id).Distinct().Count(),
            Is.EqualTo(repository.Quests.Count));

        IReadOnlyList<Quest> picked = repository.PickThree();

        Assert.That(picked, Has.Count.EqualTo(3));
        Assert.That(picked.Select(quest => quest.Id).Distinct().Count(), Is.EqualTo(3));
        Assert.That(picked.All(repository.Quests.Contains), Is.True);
    }

    [Test]
    public void QuestInstance_AddsHandlerResultTracksFinishedAndReturnsReward()
    {
        var quest = new Quest(
            Guid.NewGuid(),
            "Learn cards",
            "Learn five cards.",
            new QuestReward(42),
            5,
            (message, progress) => message is StandardSessionFinished standard ? progress + standard.LearnedCards : progress);
        var instance = new QuestInstance(quest);

        instance.HandleEvent(new MatchingSessionFinished(5, 0));
        Assert.That(instance.Progress, Is.Zero);
        Assert.That(instance.Finished(), Is.False);

        instance.HandleEvent(new StandardSessionFinished(2, 0));
        Assert.That(instance.Progress, Is.EqualTo(2));
        Assert.That(instance.Finished(), Is.False);

        instance.HandleEvent(new StandardSessionFinished(4, 1));
        Assert.That(instance.Progress, Is.EqualTo(6));
        Assert.That(instance.Finished(), Is.True);
        Assert.That(instance.Reward, Is.EqualTo(new QuestReward(42)));
        Assert.That(instance.GetReward(), Is.EqualTo(new QuestReward(42)));
    }

    [Test]
    public void QuestInstance_HandlerReturnValueReplacesProgressAndCanReset()
    {
        var quest = new Quest(
            Guid.NewGuid(),
            "Reset quest",
            "Resets progress on a matching session.",
            new QuestReward(10),
            3,
            (message, progress) => message is MatchingSessionFinished ? 0 : progress);
        var instance = new QuestInstance(quest, 2);

        instance.HandleEvent(new StandardSessionFinished(1, 0));
        Assert.That(instance.Progress, Is.EqualTo(2));

        instance.HandleEvent(new MatchingSessionFinished(5, 0));
        Assert.That(instance.Progress, Is.Zero);
        Assert.That(instance.Finished(), Is.False);
    }

    [Test]
    public void Factory_ProvidesHardModeQuestsForHardModeEvents()
    {
        IReadOnlyList<Quest> quests = new QuestFactory().CreateQuests();
        Quest[] hardModeQuests = quests.Where(quest => quest.Category == QuestCategory.HardMode).ToArray();

        Assert.That(hardModeQuests, Has.Length.EqualTo(2));
        Assert.That(hardModeQuests.All(quest => quest.HandleEvent(new StandardSessionFinished(5, 0), 0) == 0), Is.True);

        Quest sessions = hardModeQuests.Single(quest => quest.Id == Guid.Parse("a1a6c9f0-0000-4000-8000-000000000007"));
        Quest cards = hardModeQuests.Single(quest => quest.Id == Guid.Parse("a1a6c9f0-0000-4000-8000-000000000008"));

        Assert.That(sessions.HandleEvent(new HardModeSessionFinished(10, 1), 0), Is.EqualTo(1));
        Assert.That(sessions.HandleEvent(new HardModeCardCompleted(), 0), Is.Zero);
        Assert.That(cards.HandleEvent(new HardModeCardCompleted(), 4), Is.EqualTo(5));
        Assert.That(cards.HandleEvent(new HardModeSessionFinished(10, 1), 4), Is.EqualTo(4));
    }

    [Test]
    public void Repository_PickRandom_RejectsInvalidCounts()
    {
        IReadOnlyList<Quest> allQuests = new QuestFactory().CreateQuests();
        var repository = new QuestRepository(allQuests, new Random(1));
        var tooSmall = new QuestRepository(allQuests.Take(2), new Random(1));

        Assert.Throws<ArgumentOutOfRangeException>(() => tooSmall.PickThree());
        Assert.That(repository.PickRandom(2), Has.Count.EqualTo(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => repository.PickRandom(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => repository.PickRandom(repository.Quests.Count + 1));
    }

    [Test]
    public void QuestService_CreatesAndPersistsInstancesForCurrentWeekAndUpdatesProgress()
    {
        var stores = new InMemoryStores();
        var queue = new EventMessageQueue();
        var clock = new FixedLocalTimeProvider(Now);
        QuestRepository repository = CreateRepository();
        var service = new QuestService(repository, stores, clock, queue, Account);

        IReadOnlyList<Quest> selected = service.PickNewQuests();
        IReadOnlyList<QuestInstance> instances = service.CreateQuestInstances(selected);

        Assert.That(instances, Has.Count.EqualTo(3));
        Assert.That(service.CurrentWeekStart, Is.EqualTo(new DateOnly(2026, 12, 21)));
        Assert.That(service.GetCurrentInstances().Select(instance => instance.Progress),
            Is.EqualTo(new[] { 0, 0, 0 }));
        Assert.That(stores.QuestInstances[(AccountId, service.CurrentWeekStart)], Has.Count.EqualTo(3));

        queue.Publish(new StandardSessionFinished(4, 1));

        Assert.That(service.GetCurrentInstances().Select(instance => instance.Progress),
            Is.EqualTo(new[] { 4, 0, 1 }));
        Assert.That(
            stores.QuestInstances[(AccountId, service.CurrentWeekStart)]
                .Select(instance => instance.QuestId)
                .ToHashSet(),
            Is.EquivalentTo(selected.Select(quest => quest.Id)));

        var reloadedService = new QuestService(repository, stores, clock, new EventMessageQueue(), Account);
        Assert.That(reloadedService.GetCurrentInstances().Select(instance => instance.Progress),
            Is.EqualTo(new[] { 4, 0, 1 }));
    }

    [Test]
    public void QuestService_KeepsQuestsOfEachAccountSeparate()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        QuestRepository repository = CreateRepository();
        var queue = new EventMessageQueue();
        var first = new QuestService(repository, stores, clock, queue, Account);
        first.CreateQuestInstances(first.PickNewQuests());
        queue.Publish(new StandardSessionFinished(4, 1));

        var other = new QuestService(
            repository, stores, clock, new EventMessageQueue(), TestAccounts.Context(Guid.NewGuid()));

        Assert.That(other.GetCurrentInstances(), Is.Empty);
        other.CreateQuestInstances(other.PickNewQuests());
        Assert.That(other.GetCurrentInstances().Select(instance => instance.Progress), Is.All.Zero);

        var reloadedFirst = new QuestService(repository, stores, clock, new EventMessageQueue(), Account);
        Assert.That(reloadedFirst.GetCurrentInstances().Sum(instance => instance.Progress), Is.EqualTo(5));
    }

    [Test]
    public void QuestService_ReportsDaysUntilReset()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var service = new QuestService(CreateRepository(), stores, clock, new EventMessageQueue(), Account);

        Assert.That(service.CurrentDate, Is.EqualTo(new DateOnly(2026, 12, 25)));
        Assert.That(service.DaysUntilReset, Is.EqualTo(3));

        var sundayService = new QuestService(
            CreateRepository(),
            stores,
            new FixedLocalTimeProvider(Now.AddDays(2)),
            new EventMessageQueue(), Account);
        Assert.That(sundayService.DaysUntilReset, Is.EqualTo(1));
    }

    [Test]
    public void QuestService_ClaimReward_ClaimsOnceAndPersistsClaimedState()
    {
        var stores = new InMemoryStores();
        var queue = new EventMessageQueue();
        var clock = new FixedLocalTimeProvider(Now);
        QuestRepository repository = CreateRepository();
        var service = new QuestService(repository, stores, clock, queue, Account);
        service.CreateQuestInstances(service.PickNewQuests());

        queue.Publish(new StandardSessionFinished(10, 0));

        QuestInstance learnCards = service.GetCurrentInstances()
            .Single(instance => instance.Quest.DisplayName == "Learn cards");
        Assert.That(learnCards.Finished(), Is.True);
        Assert.That(learnCards.CanClaimReward, Is.True);

        Assert.That(service.ClaimReward(learnCards), Is.EqualTo(new QuestReward(50)));
        Assert.That(learnCards.RewardClaimed, Is.True);
        Assert.That(service.ClaimReward(learnCards), Is.Null);

        var reloadedService = new QuestService(repository, stores, clock, new EventMessageQueue(), Account);
        QuestInstance reloadedLearnCards = reloadedService.GetCurrentInstances()
            .Single(instance => instance.Quest.DisplayName == "Learn cards");
        Assert.That(reloadedLearnCards.RewardClaimed, Is.True);
        Assert.That(reloadedLearnCards.CanClaimReward, Is.False);
        Assert.That(reloadedService.ClaimReward(reloadedLearnCards), Is.Null);
    }

    [Test]
    public void QuestService_DoesNotReuseInstancesFromPreviousWeek()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        QuestRepository repository = CreateRepository();
        var firstWeek = new QuestService(repository, stores, clock, new EventMessageQueue(), Account);
        firstWeek.CreateQuestInstances(firstWeek.PickNewQuests());
        Assert.That(firstWeek.GetCurrentInstances(), Is.Not.Empty);

        var nextWeekClock = new FixedLocalTimeProvider(Now.AddDays(7));
        var nextWeek = new QuestService(repository, stores, nextWeekClock, new EventMessageQueue(), Account);

        Assert.That(nextWeek.CurrentWeekStart, Is.EqualTo(new DateOnly(2026, 12, 28)));
        Assert.That(nextWeek.GetCurrentInstances(), Is.Empty);
    }

    private static QuestRepository CreateRepository()
    {
        return new QuestRepository(
        [
            new Quest(
                Guid.NewGuid(),
                "Learn cards",
                "Learn cards.",
                new QuestReward(50),
                10,
                (message, progress) => message is StandardSessionFinished standard ? progress + standard.LearnedCards : progress),
            new Quest(
                Guid.NewGuid(),
                "Match pairs",
                "Match pairs.",
                new QuestReward(30),
                5,
                (message, progress) => message is MatchingSessionFinished matching ? progress + matching.MatchedCards : progress),
            new Quest(
                Guid.NewGuid(),
                "Finish sessions",
                "Finish sessions.",
                new QuestReward(40),
                2,
                (message, progress) => message is StandardSessionFinished ? progress + 1 : progress),
        ], new Random(1));
    }

    private sealed class FixedLocalTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedLocalTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
