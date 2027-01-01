using System;
using System.Linq;
using NLog;

namespace Ankilingo.Models.accounts;

/// <summary>
///     Account lookup and registration before login, outside any account scope. Everything
///     about the logged-in account goes through the scoped <see cref="AccountService" />.
/// </summary>
public class AccountRegistry
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly IAccountStore _accountStore;

    public AccountRegistry(IAccountStore accountStore)
    {
        _accountStore = accountStore ?? throw new ArgumentNullException(nameof(accountStore));
    }

    /// <summary>The account to log in at startup, or null before the first registration.</summary>
    public Account? FindAccountToLogIn() => _accountStore.ReadAll().FirstOrDefault();

    public Account CreateAccount(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Account name cannot be empty.", nameof(name));

        Account account = Account.Create(name.Trim());
        _accountStore.Upsert(account);
        Logger.Info("Account created.");
        return account;
    }
}
