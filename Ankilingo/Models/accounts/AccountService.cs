using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.accounts;

public class AccountService
{
    private readonly IAccountStore _accountStore;
    private readonly TimeProvider _timeProvider;

    public AccountService(IAccountStore accountStore, TimeProvider? timeProvider = null)
    {
        _accountStore = accountStore ?? throw new ArgumentNullException(nameof(accountStore));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Account? GetAccount() => _accountStore.ReadAll().FirstOrDefault();

    public Account CreateAccount(string name)
    {
        var account = new Account(
            Guid.NewGuid(),
            name.Trim(),
            new Streak(Today, 0, new List<DateOnly>()),
            120,
            Account.MaxStreakFreezes);
        _accountStore.Upsert(account);
        return account;
    }

    public void SaveAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        _accountStore.Upsert(account);
    }

    public void DeleteAccount(Guid id) => _accountStore.Delete(id);

    public void AddCoins(Account account, int amount)
    {
        ArgumentNullException.ThrowIfNull(account);
        account.AddCoins(amount);
        _accountStore.Upsert(account);
    }

    public void AddCoins(int amount)
    {
        Account account = GetAccount() ?? throw new InvalidOperationException("No account exists.");
        AddCoins(account, amount);
    }

    public bool IsStreakCheckedForToday()
    {
        AccountInfo? info = GetAccountInfo();
        return info is not null && info.Streak.Covers(info.Today);
    }

    public bool CheckOffStreakForToday(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        Streak updatedStreak = account.Streak.CheckOff(Today);
        if (updatedStreak == account.Streak)
        {
            return false;
        }

        account.SetStreak(updatedStreak);
        _accountStore.Upsert(account);
        return true;
    }

    public bool CheckOffStreakForToday()
    {
        Account? account = GetAccount();
        return account is not null && CheckOffStreakForToday(account);
    }

    public AccountInfo? GetAccountInfo()
    {
        Account? account = GetAccount();
        return account is not null ? GetAccountInfo(account) : null;
    }

    public AccountInfo GetAccountInfo(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        RefreshStreak(account);
        return new AccountInfo(account.Id, account.Name, account.Streak, account.Coins, account.StreakFreezes, Today);
    }

    private void RefreshStreak(Account account)
    {
        Streak reconciledStreak = account.Streak.Reconcile(Today, account.StreakFreezes);
        if (reconciledStreak != account.Streak)
        {
            int freezesUsed = reconciledStreak.FreezeDays.Count - account.Streak.FreezeDays.Count;
            if (freezesUsed > 0)
            {
                account.AddStreakFreezes(-freezesUsed);
            }

            account.SetStreak(reconciledStreak);
            _accountStore.Upsert(account);
        }
    }

    public DateOnly Today => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
}
