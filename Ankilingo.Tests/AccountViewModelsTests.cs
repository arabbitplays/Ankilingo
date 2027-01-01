using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Helpers;
using Ankilingo.Models.Helpers.Dtos;
using Ankilingo.Models.Quests;
using Ankilingo.Models.Scheduling;
using Ankilingo.Persistence.Json;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class AccountViewModelsTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void RegisterViewModel_ValidatesNameAndHandsOverTheCreatedAccount()
    {
        var stores = new InMemoryStores();
        Account? registered = null;
        var register = new RegisterViewModel(new AccountRegistry(stores), account => registered = account);

        ((ICommand)register.RegisterCommand).Execute(null);
        Assert.That(register.HasError, Is.True);
        Assert.That(registered, Is.Null);

        register.Name = "  Alice  ";
        ((ICommand)register.RegisterCommand).Execute(null);

        Assert.That(register.HasError, Is.False);
        Assert.That(registered, Is.Not.Null);
        Assert.That(registered!.Name, Is.EqualTo("Alice"));
        Assert.That(registered.Streak, Is.EqualTo(Streak.Empty));
        Assert.That(registered.StreakFreezes, Is.EqualTo(2));
        Assert.That(registered.Coins, Is.Zero);
        Assert.That(new AccountRegistry(stores).FindAccountToLogIn(), Is.EqualTo(registered));
    }

    [Test]
    public void MainViewModel_WithExistingAccount_LogsInAndOpensAccountTab()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(
                new DateOnly(2026, 12, 20),
                5,
                [new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)]),
            42,
            0,
            1);
        var accountService = TestAccounts.ServiceFor(stores, account, clock);

        var viewModel = new MainViewModel(
            TestServiceConfig.CreateCollectionService(stores),
            new ProgressService(),
            null,
            null,
            accountService);

        Assert.That(viewModel.CurrentAccountName, Is.EqualTo("Alice"));
        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<DeckMainViewModel>());

        ((ICommand)viewModel.ShowAccountCommand).Execute(null);

        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<AccountViewModel>());
        var accountView = (AccountViewModel)viewModel.CurrentViewModel;
        Assert.That(accountView.Name, Is.EqualTo("Alice"));
        Assert.That(accountView.StreakLength, Is.EqualTo(5));
        Assert.That(accountView.Coins, Is.EqualTo(42));
        Assert.That(accountView.StreakFreezes, Is.EqualTo(1));
        Assert.That(accountView.StreakIcon, Is.EqualTo("🔥"));
        Assert.That(accountView.FreezeIcon, Is.EqualTo("❄️"));
        Assert.That(accountView.MonthTitle, Does.Contain("December"));
        Assert.That(accountView.Days, Has.Length.EqualTo(42));

        // Daily goal completed: CheckOffStreakForToday lengthens the streak and Refresh shows it.
        Assert.That(accountService.CheckOffStreakForToday(), Is.True);
        accountView.Refresh();
        Assert.That(accountView.StreakLength, Is.EqualTo(6));

        ((ICommand)accountView.GoBackCommand).Execute(null);
        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<DeckMainViewModel>());
    }

    [Test]
    public void AccountViewModel_CalendarShowsFlamesFrozenFlamesAndNavigatesMonths()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(
                new DateOnly(2026, 12, 20),
                6,
                [new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)]),
            10,
            0,
            0);
        var accountService = TestAccounts.ServiceFor(stores, account, clock);
        AccountInfo info = accountService.GetAccountInfo(account);

        var viewModel = new AccountViewModel(accountService, info);

        Dictionary<int, CalendarDayViewModel> decemberDays = ToMonthDays(viewModel, 2026, 12);
        Assert.That(decemberDays[19].Kind, Is.EqualTo(CalendarDayKind.Number));
        Assert.That(decemberDays[19].Label, Is.EqualTo("19"));
        Assert.That(decemberDays[20].Kind, Is.EqualTo(CalendarDayKind.Flame));
        Assert.That(decemberDays[20].Label, Is.EqualTo("🔥"));
        Assert.That(decemberDays[23].Kind, Is.EqualTo(CalendarDayKind.FrozenFlame));
        Assert.That(decemberDays[23].Label, Is.EqualTo("❄️"));
        Assert.That(decemberDays[24].Kind, Is.EqualTo(CalendarDayKind.FrozenFlame));
        Assert.That(decemberDays[25].Kind, Is.EqualTo(CalendarDayKind.Flame));
        Assert.That(decemberDays[25].IsToday, Is.True);
        Assert.That(decemberDays[26].Kind, Is.EqualTo(CalendarDayKind.Number));

        ((ICommand)viewModel.PreviousMonthCommand).Execute(null);
        Assert.That(viewModel.MonthTitle, Does.Contain("November"));
        Dictionary<int, CalendarDayViewModel> novemberDays = ToMonthDays(viewModel, 2026, 11);
        Assert.That(novemberDays[25].Kind, Is.EqualTo(CalendarDayKind.Number));
        Assert.That(novemberDays[25].IsInCurrentMonth, Is.True);

        ((ICommand)viewModel.NextMonthCommand).Execute(null);
        Assert.That(viewModel.MonthTitle, Does.Contain("December"));
    }

    [Test]
    public void AccountViewModel_ShowsQuestsAndClaimsFinishedRewardWithHelperPopup()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var accountService = TestAccounts.Register(stores, clock: clock);
        Account account = accountService.GetAccount()!;
        var queue = new EventMessageQueue();
        var questService = new QuestService(CreateQuestRepository(), stores, clock, queue, TestAccounts.Context(account.Id));
        questService.GetOrCreateCurrentInstances();
        queue.Publish(new StandardSessionFinished(10, 0));

        var helperState = new GlobalHelperState();
        HelperService helperService = CreateHelperService(helperState, accountService, stores);
        AccountInfo info = accountService.GetAccountInfo(account)!;
        var viewModel = new AccountViewModel(
            accountService,
            info,
            null,
            null,
            questService,
            helperService);

        Assert.That(viewModel.HasQuests, Is.True);
        Assert.That(viewModel.Quests, Has.Count.EqualTo(3));
        Assert.That(viewModel.DaysUntilReset, Is.EqualTo(3));
        Assert.That(viewModel.QuestResetText, Is.EqualTo("Quests reset in 3 days"));
        Assert.That(viewModel.Quests.Any(quest => quest.IsStandardSession), Is.True);
        Assert.That(viewModel.Quests.Any(quest => quest.IsMatchingSession), Is.True);

        QuestItemViewModel finished = viewModel.Quests.Single(quest => quest.DisplayName == "Learn cards");
        Assert.That(finished.IsFinished, Is.True);
        Assert.That(finished.CanClaimReward, Is.True);
        Assert.That(finished.RewardDisplay, Is.EqualTo("50 Marx"));
        Assert.That(finished.ProgressDisplay, Is.EqualTo("10 / 10"));
        Assert.That(finished.StatusText, Is.EqualTo("Claim reward"));
        Assert.That(helperState.Current, Is.Null);

        QuestItemViewModel inProgress = viewModel.Quests.Single(quest => quest.DisplayName == "Match pairs");
        Assert.That(inProgress.CanClaimReward, Is.False);
        Assert.That(((ICommand)inProgress.ClaimCommand).CanExecute(null), Is.False);
        ((ICommand)inProgress.ClaimCommand).Execute(null);
        Assert.That(accountService.GetAccount()!.Coins, Is.Zero);
        Assert.That(helperState.Current, Is.Null);

        ((ICommand)finished.ClaimCommand).Execute(null);

        Assert.That(accountService.GetAccount()!.Coins, Is.EqualTo(50));
        Assert.That(viewModel.Coins, Is.EqualTo(50));
        Assert.That(helperState.Current, Is.Not.Null);
        Assert.That(helperState.Current!.Id, Is.EqualTo(AccountViewModel.QuestRewardHelperId));

        QuestItemViewModel claimed = viewModel.Quests.Single(quest => quest.DisplayName == "Learn cards");
        Assert.That(claimed.RewardClaimed, Is.True);
        Assert.That(claimed.CanClaimReward, Is.False);
        Assert.That(claimed.StatusText, Is.EqualTo("Claimed"));

        ((ICommand)claimed.ClaimCommand).Execute(null);
        Assert.That(accountService.GetAccount()!.Coins, Is.EqualTo(50));
    }

    [Test]
    public void MainViewModel_ShowsWeeklyQuestsInAccountView()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var accountService = TestAccounts.Register(stores, clock: clock);
        var questService = new QuestService(CreateQuestRepository(), stores, clock, new EventMessageQueue(), TestAccounts.Context(accountService.GetAccount()!.Id));
        HelperService helperService = CreateHelperService(new GlobalHelperState(), accountService, stores);
        var main = new MainViewModel(
            TestServiceConfig.CreateCollectionService(stores),
            new ProgressService(),
            null,
            null,
            accountService,
            helperService: helperService,
            questService: questService);

        ((ICommand)main.ShowAccountCommand).Execute(null);

        Assert.That(main.CurrentViewModel, Is.TypeOf<AccountViewModel>());
        var accountView = (AccountViewModel)main.CurrentViewModel;
        Assert.That(accountView.Quests, Has.Count.EqualTo(3));
        Assert.That(accountView.DaysUntilReset, Is.EqualTo(3));
    }

    private static QuestRepository CreateQuestRepository()
    {
        return new QuestRepository(
        [
            new Quest(
                Guid.NewGuid(),
                "Learn cards",
                "Learn cards.",
                new QuestReward(50),
                10,
                (message, progress) => message is StandardSessionFinished standard
                    ? progress + standard.LearnedCards
                    : progress,
                QuestCategory.StandardSession),
            new Quest(
                Guid.NewGuid(),
                "Match pairs",
                "Match pairs.",
                new QuestReward(30),
                5,
                (message, progress) => message is MatchingSessionFinished matching
                    ? progress + matching.MatchedCards
                    : progress,
                QuestCategory.MatchingSession),
            new Quest(
                Guid.NewGuid(),
                "Finish sessions",
                "Finish sessions.",
                new QuestReward(40),
                2,
                (message, progress) => message is StandardSessionFinished ? progress + 1 : progress,
                QuestCategory.StandardSession),
        ], new Random(1));
    }

    private static HelperService CreateHelperService(
        GlobalHelperState state,
        AccountService accountService,
        InMemoryStores stores)
    {
        HelperService? helperService = null;
        var factory = new HelperFactory(new Lazy<HelperService>(() => helperService!));
        var loader = new JsonReadonlyConfigLoader<List<HelperDto>>(
            Path.Combine("Assets", "Helper", "helperTexts.json"));
        var repository = new HelperRepository(loader, factory);
        helperService = new HelperService(repository, state, stores, accountService);
        return helperService;
    }

    private static Dictionary<int, CalendarDayViewModel> ToMonthDays(AccountViewModel viewModel, int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        int leadingDays = ((int)first.DayOfWeek + 6) % 7;
        return viewModel.Days
            .Skip(leadingDays)
            .Where(day => day.IsInCurrentMonth)
            .ToDictionary(day => day.Day);
    }

    private sealed class FixedLocalTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;

        public FixedLocalTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
