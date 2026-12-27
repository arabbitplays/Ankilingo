using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Ankilingo.Models.accounts;
using Ankilingo.Models.collection;
using Ankilingo.Models.progress;
using Ankilingo.ViewModels;

namespace Ankilingo.Tests;

public class AccountViewModelsTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void MainViewModel_WithoutAccount_OpensRegisterViewAndLogsInAfterRegistration()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var accountService = new AccountService(stores, clock);
        var viewModel = new MainViewModel(
            new CollectionService(stores, stores),
            new ProgressService(),
            null,
            null,
            accountService);

        Assert.That(viewModel.IsLoggedIn, Is.False);
        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<RegisterViewModel>());

        var register = (RegisterViewModel)viewModel.CurrentViewModel;
        ((ICommand)register.RegisterCommand).Execute(null);
        Assert.That(register.HasError, Is.True);
        Assert.That(viewModel.CurrentViewModel, Is.SameAs(register));

        register.Name = "  Alice  ";
        ((ICommand)register.RegisterCommand).Execute(null);

        Assert.That(viewModel.IsLoggedIn, Is.True);
        Assert.That(viewModel.CurrentAccountName, Is.EqualTo("Alice"));
        Assert.That(viewModel.CurrentViewModel, Is.TypeOf<DeckMainViewModel>());
        Assert.That(accountService.GetAccount()!.Name, Is.EqualTo("Alice"));
        Assert.That(accountService.GetAccount()!.Streak.Length, Is.EqualTo(6));
        Assert.That(accountService.GetAccount()!.StreakFreezes, Is.EqualTo(3));
        Assert.That(accountService.GetAccount()!.Coins, Is.EqualTo(120));
    }

    [Test]
    public void MainViewModel_WithExistingAccount_LogsInAndOpensAccountTab()
    {
        var stores = new InMemoryStores();
        var clock = new FixedLocalTimeProvider(Now);
        var accountService = new AccountService(stores, clock);
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(
                new DateOnly(2026, 12, 20),
                5,
                [new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)]),
            42,
            1);
        ((IAccountStore)stores).Upsert(account);

        var viewModel = new MainViewModel(
            new CollectionService(stores, stores),
            new ProgressService(),
            null,
            null,
            accountService);

        Assert.That(viewModel.IsLoggedIn, Is.True);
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
        Assert.That(accountView.CoinsIcon, Is.EqualTo("🪙"));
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
        var accountService = new AccountService(stores, clock);
        AccountInfo info = accountService.GetAccountInfo(
            new Account(
                Guid.NewGuid(),
                "Alice",
                new Streak(
                    new DateOnly(2026, 12, 20),
                    6,
                    [new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)]),
                10,
                0));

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
