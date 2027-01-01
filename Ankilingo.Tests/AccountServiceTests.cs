using System;
using Ankilingo.Models.accounts;

namespace Ankilingo.Tests;

public class AccountServiceTests
{
    private static readonly DateTimeOffset InitialNow =
        new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void CreateAccount_GrantsOnlyStandardWhiteHelperSkin()
    {
        var stores = new InMemoryStores();
        Account account = new AccountRegistry(stores).CreateAccount("Alice");

        Assert.That(account.OwnedAssets, Is.EqualTo(new[] { "WhiteCat" }));
        Assert.That(((IAccountStore)stores).Read(account.Id)!.OwnedAssets, Is.EqualTo(new[] { "WhiteCat" }));
    }

    [Test]
    public void CheckOffStreakForToday_StartsStreakOnFirstDay()
    {
        var stores = new InMemoryStores();
        Account account = Account.Create("Alice");
        ((IAccountStore)stores).Upsert(account);
        var clock = new FixedLocalTimeProvider(InitialNow);
        var service = new AccountService(stores, TestAccounts.Context(account.Id), clock);

        bool changed = service.CheckOffStreakForToday(account);

        Assert.That(changed, Is.True);
        Assert.That(account.Streak, Is.EqualTo(new Streak(new DateOnly(2026, 12, 25), 1)));
        Assert.That(((IAccountStore)stores).Read(account.Id)!.Streak, Is.EqualTo(account.Streak));
    }

    [Test]
    public void CheckOffStreakForToday_SameDayTwice_IsIdempotent()
    {
        var stores = new InMemoryStores();
        Account account = Account.Create("Alice");
        ((IAccountStore)stores).Upsert(account);
        var clock = new FixedLocalTimeProvider(InitialNow);
        var service = new AccountService(stores, TestAccounts.Context(account.Id), clock);

        Assert.That(service.CheckOffStreakForToday(account), Is.True);
        Assert.That(service.CheckOffStreakForToday(account), Is.False);
        Assert.That(account.Streak, Is.EqualTo(new Streak(new DateOnly(2026, 12, 25), 1)));
    }

    [Test]
    public void CheckOffStreakForToday_NextDay_ExtendsStreakAndKeepsFreezeDays()
    {
        var stores = new InMemoryStores();
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(new DateOnly(2026, 12, 20), 5, [new DateOnly(2026, 12, 23)]),
            10,
            0,
            0);
        ((IAccountStore)stores).Upsert(account);
        var clock = new FixedLocalTimeProvider(InitialNow); // Dec 25 follows the streak ending Dec 24
        var service = new AccountService(stores, TestAccounts.Context(account.Id), clock);

        bool changed = service.CheckOffStreakForToday(account);

        Assert.That(changed, Is.True);
        Assert.That(
            account.Streak,
            Is.EqualTo(new Streak(
                new DateOnly(2026, 12, 20),
                6,
                [new DateOnly(2026, 12, 23)])));
        Assert.That(((IAccountStore)stores).Read(account.Id)!.Streak, Is.EqualTo(account.Streak));
    }

    [Test]
    public void CheckOffStreakForToday_OnStaleStreak_OnlyLeavesItUnchanged()
    {
        var stores = new InMemoryStores();
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(new DateOnly(2026, 12, 20), 3),
            10,
            0,
            2);
        ((IAccountStore)stores).Upsert(account);
        var clock = new FixedLocalTimeProvider(InitialNow); // Dec 25; Dec 23 and Dec 24 were missed
        var service = new AccountService(stores, TestAccounts.Context(account.Id), clock);

        Assert.That(service.CheckOffStreakForToday(account), Is.False);
        Assert.That(account.Streak, Is.EqualTo(new Streak(new DateOnly(2026, 12, 20), 3)));
        Assert.That(account.StreakFreezes, Is.EqualTo(2));
    }

    [Test]
    public void CheckOffStreakForToday_DateBeforeStreakStart_LeavesStreakUnchanged()
    {
        var stores = new InMemoryStores();
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(new DateOnly(2026, 12, 25), 3),
            10,
            0,
            2);
        ((IAccountStore)stores).Upsert(account);
        var clock = new FixedLocalTimeProvider(InitialNow.AddDays(-1));
        var service = new AccountService(stores, TestAccounts.Context(account.Id), clock);

        Assert.That(service.CheckOffStreakForToday(account), Is.False);
        Assert.That(account.Streak, Is.EqualTo(new Streak(new DateOnly(2026, 12, 25), 3)));
        Assert.That(account.Coins, Is.EqualTo(10));
        Assert.That(account.StreakFreezes, Is.EqualTo(2));
    }

    [Test]
    public void CheckOffStreakForToday_WithoutExplicitAccount_UsesLoggedInAccount()
    {
        var stores = new InMemoryStores();
        var service = TestAccounts.Register(stores, clock: new FixedLocalTimeProvider(InitialNow));

        Assert.That(service.CheckOffStreakForToday(), Is.True);
        Assert.That(service.CheckOffStreakForToday(), Is.False);
        Assert.That(service.GetAccount()!.Streak, Is.EqualTo(Streak.StartOn(new DateOnly(2026, 12, 25))));
    }

    [Test]
    public void CreateAccount_StartsWithTwoFreezesAndNothingElse()
    {
        var stores = new InMemoryStores();
        var service = TestAccounts.Register(stores, clock: new FixedLocalTimeProvider(InitialNow));
        Account account = service.GetAccount()!;

        Assert.That(account.Name, Is.EqualTo("Alice"));
        Assert.That(account.Streak, Is.EqualTo(Streak.Empty));
        Assert.That(account.Coins, Is.Zero);
        Assert.That(account.StreakFreezes, Is.EqualTo(2));
        Assert.That(((IAccountStore)stores).Read(account.Id), Is.EqualTo(account));

        AccountInfo info = service.GetAccountInfo(account);
        Assert.That(info.StreakLength, Is.Zero);
        Assert.That(info.StreakFreezes, Is.EqualTo(2));
        Assert.That(info.Coins, Is.Zero);
        Assert.That(info.Streak.Covers(info.Today), Is.False);
        Assert.That(service.CheckOffStreakForToday(account), Is.True);
        Assert.That(account.Streak.Length, Is.EqualTo(1));
    }

    [Test]
    public void GetAccountInfo_WhenLoggedInAccountWasDeleted_ReturnsNull()
    {
        var stores = new InMemoryStores();
        var service = new AccountService(stores, TestAccounts.Context(Guid.NewGuid()), new FixedLocalTimeProvider(InitialNow));

        Assert.That(service.GetAccountInfo(), Is.Null);
    }

    [Test]
    public void GetAccountInfo_DoesNotCheckOffToday()
    {
        var stores = new InMemoryStores();
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(new DateOnly(2026, 12, 20), 5),
            42,
            0,
            2);
        ((IAccountStore)stores).Upsert(account);
        var clock = new FixedLocalTimeProvider(InitialNow); // streak ends Dec 24, today is Dec 25
        var service = new AccountService(stores, TestAccounts.Context(account.Id), clock);

        AccountInfo? info = service.GetAccountInfo();

        Assert.That(info, Is.Not.Null);
        Assert.That(info!.AccountId, Is.EqualTo(account.Id));
        Assert.That(info.Name, Is.EqualTo("Alice"));
        Assert.That(info.StreakLength, Is.EqualTo(5));
        Assert.That(info.Coins, Is.EqualTo(42));
        Assert.That(info.StreakFreezes, Is.EqualTo(2));
        Assert.That(info.Today, Is.EqualTo(new DateOnly(2026, 12, 25)));
        Assert.That(info.Streak.Covers(info.Today), Is.False);
        Assert.That(info.Streak.FreezeDays, Is.Empty);

        // Fulfilling the daily goal afterwards checks off today.
        Assert.That(service.CheckOffStreakForToday(account), Is.True);
        Assert.That(account.Streak.Length, Is.EqualTo(6));
    }

    [Test]
    public void GetAccountInfo_AppliesFreezesToPastDaysOnly()
    {
        var stores = new InMemoryStores();
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(new DateOnly(2026, 12, 20), 3),
            42,
            0,
            2);
        ((IAccountStore)stores).Upsert(account);
        var clock = new FixedLocalTimeProvider(InitialNow); // Dec 25; missed Dec 23 and Dec 24
        var service = new AccountService(stores, TestAccounts.Context(account.Id), clock);

        AccountInfo? info = service.GetAccountInfo();

        Assert.That(info, Is.Not.Null);
        Assert.That(info!.Streak.StartDate, Is.EqualTo(new DateOnly(2026, 12, 20)));
        Assert.That(info.StreakLength, Is.EqualTo(5));
        Assert.That(info.Streak.FreezeDays, Is.EqualTo(new[]
        {
            new DateOnly(2026, 12, 23),
            new DateOnly(2026, 12, 24),
        }));
        Assert.That(info.Streak.Covers(info.Today), Is.False);
        Assert.That(info.StreakFreezes, Is.Zero);
        Assert.That(info.Coins, Is.EqualTo(42));
        Assert.That(info.Streak.GetDayKind(new DateOnly(2026, 12, 23)), Is.EqualTo(CalendarDayKind.FrozenFlame));
        Assert.That(info.Streak.GetDayKind(new DateOnly(2026, 12, 25)), Is.EqualTo(CalendarDayKind.Number));

        // Reconciling again and checking off today both stay consistent.
        Assert.That(service.GetAccountInfo()!.StreakLength, Is.EqualTo(5));
        Assert.That(service.CheckOffStreakForToday(account), Is.True);
        Assert.That(account.Streak.Length, Is.EqualTo(6));
        Assert.That(account.Streak.GetDayKind(new DateOnly(2026, 12, 25)), Is.EqualTo(CalendarDayKind.Flame));
        Assert.That(service.GetAccountInfo()!.StreakLength, Is.EqualTo(6));
    }

    [Test]
    public void GetAccountInfo_WithoutEnoughFreezes_ResetsStreakWithoutCheckingOffToday()
    {
        var stores = new InMemoryStores();
        var account = new Account(
            Guid.NewGuid(),
            "Alice",
            new Streak(new DateOnly(2026, 12, 20), 3, [new DateOnly(2026, 12, 21)]),
            42,
            0,
            1);
        ((IAccountStore)stores).Upsert(account);
        var clock = new FixedLocalTimeProvider(InitialNow); // 2 missed days, only 1 freeze
        var service = new AccountService(stores, TestAccounts.Context(account.Id), clock);

        AccountInfo? info = service.GetAccountInfo();

        Assert.That(info, Is.Not.Null);
        Assert.That(info!.Streak, Is.EqualTo(Streak.Empty));
        Assert.That(info.StreakLength, Is.Zero);
        Assert.That(info.StreakFreezes, Is.EqualTo(1));
        Assert.That(info.Coins, Is.EqualTo(42));
        Assert.That(((IAccountStore)stores).Read(account.Id)!.Streak, Is.EqualTo(Streak.Empty));

        Assert.That(service.CheckOffStreakForToday(account), Is.True);
        Assert.That(account.Streak, Is.EqualTo(Streak.StartOn(new DateOnly(2026, 12, 25))));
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
