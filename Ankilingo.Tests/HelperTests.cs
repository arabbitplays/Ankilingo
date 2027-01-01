using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.hard;
using Ankilingo.Models.helper;
using Ankilingo.Models.helper.buttons;
using Ankilingo.Models.helper.sprites;
using Ankilingo.Models.progress;
using Ankilingo.Models.session;
using Ankilingo.Services.Config;
using Ankilingo.Services.Helper;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class HelperTests
{
    [Test]
    public void StandardGame_ShowsHalfwayHelperOnceAfterReachingFiftyPercent()
    {
        DateTimeOffset now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);
        var stores = new InMemoryStores();
        var progressService = new ProgressService(clock);
        var cardService = new CardService(clock, stores);

        List<Card> cards =
        [
            MakeCard("Front 1", "Back 1", now),
            MakeCard("Front 2", "Back 2", now),
            MakeCard("Front 3", "Back 3", now),
            MakeCard("Front 4", "Back 4", now),
        ];
        var runner = new StandardModeRunner(
            new StandardModeSession(cards, []),
            progressService,
            cardService,
            clock);

        var accountService = TestAccounts.Register(stores, "Tester");
        var state = new GlobalHelperState();
        HelperService helperService = CreateHelperService(state, accountService, stores);
        var viewModel = new StandardGameViewModel(runner, () => { }, null, helperService);

        AnswerGood(viewModel);
        Assert.That(viewModel.ProgressPercent, Is.EqualTo(25));
        Assert.That(state.Current, Is.Null);

        AnswerGood(viewModel);
        Assert.That(viewModel.ProgressPercent, Is.EqualTo(50));
        Assert.That(state.Current, Is.Not.Null);
        Assert.That(state.Current!.Id, Is.EqualTo("lesson_halfway"));

        state.Current.Close();
        Assert.That(state.Current, Is.Null);

        AnswerGood(viewModel);
        Assert.That(viewModel.ProgressPercent, Is.EqualTo(75));
        Assert.That(state.Current, Is.Null);
    }

    [Test]
    public void HardModeGame_ShowsHalfwayHelperOnceAfterReachingFiftyPercent()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores, "Tester");
        var state = new GlobalHelperState();
        HelperService helperService = CreateHelperService(state, accountService, stores);

        List<Card> cards =
        [
            MakeCard("Front 1", "Back 1", DateTimeOffset.UtcNow),
            MakeCard("Front 2", "Back 2", DateTimeOffset.UtcNow),
            MakeCard("Front 3", "Back 3", DateTimeOffset.UtcNow),
            MakeCard("Front 4", "Back 4", DateTimeOffset.UtcNow),
        ];
        var runner = new HardModeRunner(new HardModeSession(cards, new Random(1)));
        var viewModel = new HardModeGameViewModel(runner, () => { }, helperService: helperService);

        AnswerHardCorrect(viewModel);
        Assert.That(viewModel.ProgressPercent, Is.EqualTo(25));
        Assert.That(state.Current, Is.Null);

        AnswerHardCorrect(viewModel);
        Assert.That(viewModel.ProgressPercent, Is.EqualTo(50));
        Assert.That(state.Current, Is.Not.Null);
        Assert.That(state.Current!.Id, Is.EqualTo("lesson_halfway"));

        state.Current.Close();
        Assert.That(state.Current, Is.Null);

        AnswerHardCorrect(viewModel);
        Assert.That(viewModel.ProgressPercent, Is.EqualTo(75));
        Assert.That(state.Current, Is.Null);
    }

    private static void AnswerHardCorrect(HardModeGameViewModel viewModel)
    {
        viewModel.ShowAnswerCommand.Execute(null);
        viewModel.AnswerCorrectCommand.Execute(null);
    }

    [Test]
    public void SetSpriteSet_SwitchesCurrentSpriteSetByName()
    {
        var stores = new InMemoryStores();
        var accountService = new AccountService(stores, TestAccounts.Context(Guid.NewGuid()));
        var state = new GlobalHelperState();
        HelperService helperService = CreateHelperService(state, accountService, stores);

        Assert.That(helperService.CurrentSpriteSet, Is.TypeOf<HelperSpriteSet>());
        Assert.That(((HelperSpriteSet)helperService.CurrentSpriteSet).Name, Is.EqualTo("WhiteCat"));

        helperService.SetSpriteSet("Midnight");

        Assert.That(((HelperSpriteSet)helperService.CurrentSpriteSet).Name, Is.EqualTo("Midnight"));
        Assert.That(
            helperService.CurrentSpriteSet.GetSpritePath(SpriteType.SMILE),
            Is.EqualTo(Path.Combine(
                AppContext.BaseDirectory,
                "Assets",
                "Helper",
                "Midnight",
                "Smile.png")));
    }

    [Test]
    public void MuteHelper_PersistsForCurrentAccountAndBlocksFutureShow()
    {
        var stores = new InMemoryStores();
        var accountService = TestAccounts.Register(stores, "Tester");
        Account account = accountService.GetAccount()!;
        var state = new GlobalHelperState();
        HelperService helperService = CreateHelperService(state, accountService, stores);

        helperService.MuteHelper("lesson_halfway");

        Assert.That(helperService.HelperIsMuted("lesson_halfway"), Is.True);
        Assert.That(((IMutedHelperStore)stores).IsMuted(account.Id, "lesson_halfway"), Is.True);

        helperService.Show("lesson_halfway");

        Assert.That(state.Current, Is.Null);
    }

    [Test]
    public void MuteHelper_WithoutAccount_DoesNotThrowOrPersist()
    {
        var stores = new InMemoryStores();
        var accountService = new AccountService(stores, TestAccounts.Context(Guid.NewGuid()));
        var state = new GlobalHelperState();
        HelperService helperService = CreateHelperService(state, accountService, stores);

        Assert.DoesNotThrow(() => helperService.MuteHelper("lesson_halfway"));
        Assert.That(helperService.HelperIsMuted("lesson_halfway"), Is.False);
        Assert.That(stores.MutedHelpers, Is.Empty);
    }

    private static void AnswerGood(StandardGameViewModel viewModel)
    {
        viewModel.ShowAnswerCommand.Execute(null);
        viewModel.AnswerOptions.Single(option => option.Label == "Good").Command.Execute(null);
    }

    private static HelperService CreateHelperService(
        GlobalHelperState state,
        AccountService accountService,
        IMutedHelperStore mutedHelperStore)
    {
        HelperService? helperService = null;
        var factory = new HelperFactory(new Lazy<HelperService>(() => helperService!));
        var loader = new InMemoryConfigLoader<List<HelperDto>>(
        [
            new HelperDto(
                "lesson_halfway",
                true,
                [
                    new HelperStateDto(
                        SpriteType.SMILE,
                        "You're halfway through this lesson.",
                        [new ButtonDto("Thanks", ButtonType.CLOSE)])
                ])
        ]);
        var repository = new HelperRepository(loader, factory);
        helperService = new HelperService(
            repository,
            state,
            mutedHelperStore,
            accountService);
        return helperService;
    }

    private static Card MakeCard(string front, string back, DateTimeOffset dueUtc) =>
        new(Guid.NewGuid(), Guid.NewGuid(), new Progress(ProgressState.BACKLOG, 2), dueUtc, front, back);

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class InMemoryConfigLoader<T> : IConfigLoader<T> where T : new()
    {
        private readonly T _value;

        public InMemoryConfigLoader(T value) => _value = value;

        public T Load() => _value;
    }
}
