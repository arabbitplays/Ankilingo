using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.events;
using Ankilingo.Models.hard;
using Ankilingo.Models.progress;

namespace Ankilingo.Tests;

public class HardModeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void Service_SelectsTopTenLapsedCardsFromUnlockedDecksOnly()
    {
        var stores = new InMemoryStores();
        var collectionService = new CollectionService(stores, stores);
        Deck unlocked = Deck.Create("Unlocked");
        unlocked.Unlock();
        var unlockedCards = new List<Card>();
        for (int lapses = 0; lapses < 12; lapses++)
        {
            Card card = MakeCard($"Front{lapses}", $"Back{lapses}", lapses);
            unlockedCards.Add(card);
            stores.Cards[card.Id] = card;
            unlocked.AddCard(card);
        }
        stores.Decks[unlocked.Id] = unlocked;

        Deck locked = Deck.Create("Locked");
        Card lockedHardest = MakeCard("LockedFront", "LockedBack", lapses: 100);
        stores.Cards[lockedHardest.Id] = lockedHardest;
        locked.AddCard(lockedHardest);
        stores.Decks[locked.Id] = locked;

        var service = new HardModeService(collectionService, new Random(1));
        HardModeSession? session = service.CreateSession();

        Assert.That(session, Is.Not.Null);
        Assert.That(session!.Cards, Has.Count.EqualTo(HardModeService.MaxCardsPerSession));
        Assert.That(session.Cards.Select(card => card.Lapses).OrderByDescending(lapses => lapses),
            Is.EqualTo(new[] { 11, 10, 9, 8, 7, 6, 5, 4, 3, 2 }));
        Assert.That(session.Cards.Any(card => card.Id == lockedHardest.Id), Is.False);
        Assert.That(session.Cards.All(card => unlockedCards.Contains(card)), Is.True);
    }

    [Test]
    public void Service_ReturnsNullWhenNoUnlockedCardsExist()
    {
        var stores = new InMemoryStores();
        var collectionService = new CollectionService(stores, stores);
        Deck locked = Deck.Create("Locked");
        Card card = MakeCard("Front", "Back", 5);
        locked.AddCard(card);
        stores.Decks[locked.Id] = locked;
        var service = new HardModeService(collectionService, new Random(1));

        Assert.That(service.CreateSession(), Is.Null);
        Assert.That(service.CreateRunner(), Is.Null);
    }

    [Test]
    public void Runner_FalseAnswerRequeuesCardWithDifferentJobAndDoesNotTouchCard()
    {
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(HardModeSessionFinished));
        Card card = MakeCard("Front", "Back", lapses: 5);
        var session = new HardModeSession([card], new Random(1));
        var runner = new HardModeRunner(session, queue);

        HardModePrompt first = runner.PickNewCard();
        Assert.That(first.Card.Id, Is.EqualTo(card.Id));
        Assert.That(first.JobDescription, Is.Not.Empty);
        Assert.That(runner.CurrentPrompt, Is.EqualTo(first));

        runner.AnswerCard(first, HardModeAnswer.False);

        Assert.That(runner.FalseAnswers, Is.EqualTo(1));
        Assert.That(runner.CardsAnswered, Is.EqualTo(1));
        Assert.That(runner.CompletedCards, Is.Zero);
        Assert.That(runner.IsFinished(), Is.False);
        Assert.That(events, Is.Empty);
        Assert.That(card.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 2)));
        Assert.That(card.DueUtc, Is.EqualTo(Now.AddDays(1)));
        Assert.That(card.Lapses, Is.EqualTo(5));

        HardModePrompt second = runner.PickNewCard();
        Assert.That(second.Card.Id, Is.EqualTo(card.Id));
        Assert.That(second.Job, Is.Not.EqualTo(first.Job));

        runner.AnswerCard(second, HardModeAnswer.False);
        HardModePrompt third = runner.PickNewCard();
        Assert.That(third.Job, Is.Not.EqualTo(second.Job));
        Assert.That(runner.FalseAnswers, Is.EqualTo(2));

        runner.AnswerCard(third, HardModeAnswer.Correct);

        Assert.That(runner.CompletedCards, Is.EqualTo(1));
        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0], Is.EqualTo(new HardModeSessionFinished(1, 2)));
    }

    [Test]
    public void Runner_CompletesSessionAndPublishesEventOnce()
    {
        var queue = new EventMessageQueue();
        var events = new List<EventMessage>();
        queue.Subscribe(events.Add, typeof(HardModeSessionFinished));
        Card first = MakeCard("Front1", "Back1", lapses: 3);
        Card second = MakeCard("Front2", "Back2", lapses: 2);
        var session = new HardModeSession([first, second], new Random(2));
        int finishedCallbacks = 0;
        var runner = new HardModeRunner(session, queue, () => finishedCallbacks++);

        HardModePrompt prompt1 = runner.PickNewCard();
        runner.AnswerCard(prompt1, HardModeAnswer.Correct);
        Assert.That(runner.IsFinished(), Is.False);

        runner.AnswerCard(runner.PickNewCard(), HardModeAnswer.False);
        runner.AnswerCard(runner.PickNewCard(), HardModeAnswer.Correct);

        Assert.That(runner.CompletedCards, Is.EqualTo(2));
        Assert.That(runner.CardsAnswered, Is.EqualTo(3));
        Assert.That(runner.FalseAnswers, Is.EqualTo(1));
        Assert.That(runner.IsFinished(), Is.True);
        Assert.That(finishedCallbacks, Is.EqualTo(1));
        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0], Is.EqualTo(new HardModeSessionFinished(2, 1)));
    }

    [Test]
    public void JobDescriptions_AreDefinedForEveryJob()
    {
        foreach (HardModeJob job in Enum.GetValues<HardModeJob>())
        {
            Assert.That(HardModeJobText.GetDescription(job), Is.Not.Empty);
        }
    }

    private static Card MakeCard(string front, string back, int lapses)
    {
        return new Card(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Progress(ProgressState.BACKLOG, 2),
            Now.AddDays(1),
            front,
            back,
            lapses: lapses);
    }
}
