using System;
using System.Collections.Generic;
using System.Linq;
using NLog;

namespace Ankilingo.Models.accounts;

public class AccountService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly IAccountStore _accountStore;
    private readonly TimeProvider _timeProvider;

    public AccountService(IAccountStore accountStore, TimeProvider? timeProvider = null)
    {
        _accountStore = accountStore ?? throw new ArgumentNullException(nameof(accountStore));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public DateOnly Today => LocalDay.GetDate(_timeProvider.GetLocalNow());

    public Account? GetAccount()
    {
        return _accountStore.ReadAll().FirstOrDefault();
    }

    public Account CreateAccount(string name)
    {
        Account account = Account.Create(name.Trim());
        _accountStore.Upsert(account);
        Logger.Info("Account created.");
        return account;
    }

    public void SaveAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        _accountStore.Upsert(account);
    }

    public void DeleteAccount(Guid id)
    {
        _accountStore.Delete(id);
    }

    public void AddCoins(Account account, int amount)
    {
        ArgumentNullException.ThrowIfNull(account);
        account.AddCoins(amount);
        _accountStore.Upsert(account);
    }

    public void AddCoins(int amount)
    {
        var account = GetAccount() ?? throw new InvalidOperationException("No account exists.");
        AddCoins(account, amount);
    }

    public bool IsStreakCheckedForToday()
    {
        var info = GetAccountInfo();
        return info is not null && info.Streak.Covers(info.Today);
    }

    public bool CheckOffStreakForToday(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        var updatedStreak = account.Streak.CheckOff(Today);
        if (updatedStreak == account.Streak) return false;

        account.SetStreak(updatedStreak);
        _accountStore.Upsert(account);
        Logger.Info("Streak renewed for {0}: length {1}.", Today, account.Streak.Length);
        return true;
    }

    public bool CheckOffStreakForToday()
    {
        var account = GetAccount();
        return account is not null && CheckOffStreakForToday(account);
    }

    public AccountInfo? GetAccountInfo()
    {
        var account = GetAccount();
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
        var reconciledStreak = account.Streak.Reconcile(Today, account.StreakFreezes);
        if (reconciledStreak != account.Streak)
        {
            var freezesUsed = reconciledStreak.FreezeDays.Count - account.Streak.FreezeDays.Count;
            if (freezesUsed > 0) account.AddStreakFreezes(-freezesUsed);

            if (reconciledStreak.Length == 0)
            {
                Logger.Warn("Streak reset on {0} after missed days; no available freeze covered the gap.", Today);
            }
            else if (freezesUsed > 0)
            {
                Logger.Info("Streak preserved on {0} by applying {1} freeze(s).", Today, freezesUsed);
            }

            account.SetStreak(reconciledStreak);
            _accountStore.Upsert(account);
        }
    }
}
