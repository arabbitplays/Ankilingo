using Ankilingo.Models.Accounts;

namespace Ankilingo.Tests;

/// <summary>Sets up services the way an account scope does: for one logged-in account.</summary>
internal static class TestAccounts
{
    public static AccountContext Context(Guid accountId)
    {
        var context = new AccountContext();
        context.SetAccount(accountId);
        return context;
    }

    /// <summary>An account service logged in to <paramref name="account" />, which is stored first.</summary>
    public static AccountService ServiceFor(IAccountStore store, Account account, TimeProvider? clock = null)
    {
        store.Upsert(account);
        return new AccountService(store, Context(account.Id), clock);
    }

    /// <summary>Registers a new account and returns a service logged in to it.</summary>
    public static AccountService Register(IAccountStore store, string name = "Alice", TimeProvider? clock = null)
    {
        Account account = new AccountRegistry(store).CreateAccount(name);
        return new AccountService(store, Context(account.Id), clock);
    }
}
