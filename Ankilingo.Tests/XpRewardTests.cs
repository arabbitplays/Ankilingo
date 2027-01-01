using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.events;
using Ankilingo.Models.helper;
using Ankilingo.Models.helper.buttons;
using Ankilingo.Models.matching;
using Ankilingo.Models.progress;
using Ankilingo.Models.progression;
using Ankilingo.Models.quests;
using Ankilingo.Models.session;
using Ankilingo.Models.shop;
using Ankilingo.Services.Config;
using Ankilingo.Services.Helper;
using Ankilingo.ViewModels;
using Ankilingo.Services.Accounts;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo.Tests;

public class XpRewardTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void SessionRewardService_GrantsXpAndPublishesEventForAllModes()
    {
        var stores = new InMemoryStores();
        var clock = new FixedTimeProvider(Now);
        var accountService = TestAccounts.Register(stores, "Alice", clock);
        var account = accountService.GetAccount()!;
        var queue = new EventMessageQueue();
        var received = new List<XpGained>();
        queue.Subscribe(msg => received.Add((XpGained)msg), typeof(XpGained));

        var rewards = new SessionRewardService(accountService, queue);

        int stdCoins = rewards.AwardStandardSessionCompletion();
        int hardCoins = rewards.AwardHardModeSessionCompletion();
        int matchCoins = rewards.AwardMatchingPairs(12, 4); // 3 + 4 = 7 coins -> round(12.6) = 13 XP

        Assert.That(stdCoins, Is.EqualTo(100));
        Assert.That(hardCoins, Is.EqualTo(20));
        Assert.That(matchCoins, Is.EqualTo(7));
        Assert.That(accountService.GetAccount()!.Xp, Is.EqualTo(180 + 36 + 13));

        Assert.That(received, Has.Count.EqualTo(3));
        Assert.That(received[0], Is.EqualTo(new XpGained(100, 180, 0, 180)));
        Assert.That(received[1], Is.EqualTo(new XpGained(20, 36, 180, 216)));
        Assert.That(received[2], Is.EqualTo(new XpGained(7, 13, 216, 229)));
    }

    [Test]
    public void SessionRewardService_WithoutAccount_ReturnsZeroAndPublishesNothing()
    {
        var stores = new InMemoryStores();
        var accountService = new AccountService(stores, TestAccounts.Context(Guid.NewGuid()), new FixedTimeProvider(Now));
        var queue = new EventMessageQueue();
        var received = new List<EventMessage>();
        queue.Subscribe(received.Add);

        var rewards = new SessionRewardService(accountService, queue);

        Assert.That(rewards.AwardStandardSessionCompletion(), Is.EqualTo(0));
        Assert.That(received, Is.Empty);
    }

    [Test]
    public void QuestClaimAndShopPurchase_DoNotGrantXp()
    {
        var stores = new InMemoryStores();
        var clock = new FixedTimeProvider(Now);
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 500, xp: 100, streakFreezes: 0);
        var accountService = TestAccounts.ServiceFor(stores, account, clock);

        var quest = new Quest(
            Guid.NewGuid(),
            "Finish session",
            "Finish one.",
            new QuestReward(40),
            1,
            (msg, prog) => msg is StandardSessionFinished ? prog + 1 : prog,
            QuestCategory.StandardSession);
        var quest2 = new Quest(
            Guid.NewGuid(),
            "Match pairs",
            "Match pairs.",
            new QuestReward(30),
            5,
            (msg, prog) => msg is MatchingSessionFinished m ? prog + m.MatchedCards : prog,
            QuestCategory.MatchingSession);
        var quest3 = new Quest(
            Guid.NewGuid(),
            "Hard mode",
            "Hard mode.",
            new QuestReward(50),
            2,
            (msg, prog) => msg is HardModeSessionFinished h ? prog + h.CompletedCards : prog,
            QuestCategory.HardMode);
        var eventQueue = new EventMessageQueue();
        var questRepo = new QuestRepository([quest, quest2, quest3], new Random(1));
        var questService = new QuestService(questRepo, stores, clock, eventQueue);
        _ = questService.GetOrCreateCurrentInstances();
        eventQueue.Publish(new StandardSessionFinished(1, 0));

        var accountVm = new AccountViewModel(accountService, accountService.GetAccountInfo()!, questService: questService);
        accountVm.Quests.Single(q => q.DisplayName == "Finish session").ClaimCommand.Execute(null);

        Assert.That(accountService.GetAccount()!.Coins, Is.EqualTo(540));
        Assert.That(accountService.GetAccount()!.Xp, Is.EqualTo(100));

        var shop = new ShopFactory(accountService).CreateShop(accountService.GetAccount()!);
        var shopItem = shop.Items.First(item => item.Name == ShopFactory.StreakFreezeName);
        Assert.That(shop.Buy(shopItem), Is.True);

        Assert.That(accountService.GetAccount()!.Xp, Is.EqualTo(100));
    }

    [Test]
    public void StandardSessionLevelUp_FollowsCelebrationThenOverlayThenHelper()
    {
        using ServiceProvider provider = TestServiceConfig.BuildServices(Now);
        var stores = provider.GetRequiredService<InMemoryStores>();
        using AccountScope scope = TestServiceConfig.LogIn(provider, Account.Create("Alice"));
        var helperState = scope.GetRequiredService<GlobalHelperState>();

        SeedUnlockedDeckWithDueCard(stores);

        var main = scope.GetRequiredService<MainViewModel>();
        Assert.That(main.CurrentLevel, Is.EqualTo(1));

        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartStandardCommand.Execute(null);
        var game = (StandardGameViewModel)main.CurrentViewModel;

        game.ShowAnswerCommand.Execute(null);
        game.AnswerOptions.Single(option => option.Label == "Good").Command.Execute(null);

        // Celebration shows first, level-up waits.
        Assert.That(main.Celebration.IsVisible, Is.True);
        Assert.That(main.LevelUp.IsVisible, Is.False);
        Assert.That(main.CurrentLevel, Is.EqualTo(2));

        // Dismiss celebration -> level-up overlay appears.
        main.Celebration.DismissCommand.Execute(null);
        Assert.That(main.Celebration.IsVisible, Is.False);
        Assert.That(main.LevelUp.IsVisible, Is.True);
        Assert.That(main.LevelUp.FinalLevel, Is.EqualTo(2));
        Assert.That(main.LevelUp.Sequence.Count(step => step.LevelAfterFill.HasValue), Is.EqualTo(1));

        // Dismiss level-up -> helper queue contains level_up.
        main.LevelUp.DismissCommand.Execute(null);
        Assert.That(main.LevelUp.IsVisible, Is.False);
        Assert.That(main.CurrentLevel, Is.EqualTo(2));

        var helperIds = DrainHelperIds(helperState);
        Assert.That(helperIds, Does.Contain(HelperIds.LevelUp));
    }

    [Test]
    public void MultiLevelJump_AndEscapePrecedence_WorkAsExpected()
    {
        using ServiceProvider provider = TestServiceConfig.BuildServices(Now);
        using AccountScope scope = TestServiceConfig.LogIn(
            provider,
            new Account(Guid.NewGuid(), "Alice", Streak.Empty, 0, xp: 100, streakFreezes: 0));
        var queue = scope.GetRequiredService<EventMessageQueue>();

        var main = scope.GetRequiredService<MainViewModel>();

        main.Celebration.Show("Done", "Finished");
        queue.Publish(new XpGained(200, 360, 100, 460));

        // Escape dismisses celebration first while level-up is pending.
        Assert.That(main.HandleEscape(), Is.True);
        Assert.That(main.Celebration.IsVisible, Is.False);
        Assert.That(main.LevelUp.IsVisible, Is.True);
        Assert.That(main.LevelUp.Sequence.Count(step => step.LevelAfterFill.HasValue), Is.EqualTo(2));

        main.LevelUp.SnapToFinal();
        Assert.That(main.LevelUp.IsAnimationComplete, Is.True);
        Assert.That(main.LevelUp.FinalLevel, Is.EqualTo(3));

        // Escape dismisses level-up before anything else.
        main.Celebration.Show("Other", "Should stay open");
        Assert.That(main.HandleEscape(), Is.True);
        Assert.That(main.LevelUp.IsVisible, Is.False);
        Assert.That(main.Celebration.IsVisible, Is.True);
    }

    [Test]
    public void NoThresholdCrossed_DoesNotShowLevelUpOverlay()
    {
        using ServiceProvider provider = TestServiceConfig.BuildServices(Now);
        var stores = provider.GetRequiredService<InMemoryStores>();

        // Level 2 spans [120, 360); +180 XP -> 300 XP stays on level 2.
        using AccountScope scope = TestServiceConfig.LogIn(
            provider,
            new Account(Guid.NewGuid(), "Alice", Streak.Empty, 0, xp: 120, streakFreezes: 0));
        SeedUnlockedDeckWithDueCard(stores);

        var main = scope.GetRequiredService<MainViewModel>();
        main.OpenLearningCommand.Execute(null);
        ((LearningViewModel)main.CurrentViewModel).StartStandardCommand.Execute(null);
        var game = (StandardGameViewModel)main.CurrentViewModel;

        game.ShowAnswerCommand.Execute(null);
        game.AnswerOptions.Single(option => option.Label == "Good").Command.Execute(null);

        Assert.That(main.Celebration.IsVisible, Is.True);
        main.Celebration.DismissCommand.Execute(null);
        Assert.That(main.LevelUp.IsVisible, Is.False);
        Assert.That(main.CurrentLevel, Is.EqualTo(2));
    }

    [Test]
    public void HelperTextsJson_ContainsLevelUpWithFourCloseStatesAndAllHelperIds()
    {
        var loader = new JsonReadonlyConfigLoader<List<HelperDto>>(
            Path.Combine("Assets", "Helper", "helperTexts.json"));
        List<HelperDto> entries = loader.Load();

        HelperDto levelUp = entries.Single(entry => entry.Id == HelperIds.LevelUp);
        Assert.That(levelUp.ShowOnce, Is.False);
        Assert.That(levelUp.CanBeMuted, Is.False);
        Assert.That(levelUp.States, Has.Length.EqualTo(4));
        foreach (var state in levelUp.States)
        {
            Assert.That(state.Text, Is.Not.Empty);
            Assert.That(state.Buttons.Any(button => button.Type == ButtonType.CLOSE), Is.True);
        }

        string[] allIds = typeof(HelperIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();

        foreach (string id in allIds)
        {
            Assert.That(entries.Any(entry => entry.Id == id), Is.True, $"Missing helper id '{id}' in helperTexts.json");
        }
    }

    private static void SeedUnlockedDeckWithDueCard(InMemoryStores stores)
    {
        var card = new Card(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Progress(ProgressState.BACKLOG, 2),
            Now,
            "Front",
            "Back");
        stores.Cards[card.Id] = card;
        Deck deck = Deck.Create("Unlocked");
        deck.Unlock();
        stores.AddCardToDeck(deck, card);
        stores.Decks[deck.Id] = deck;
    }

    private static List<string> DrainHelperIds(GlobalHelperState state)
    {
        var ids = new List<string>();
        while (state.Current is { } current)
        {
            ids.Add(current.Id);
            var button = current.CurrentState.Buttons.First();
            button.Click();
        }

        return ids;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
