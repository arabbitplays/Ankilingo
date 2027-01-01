using System;

namespace Ankilingo.Models.Accounts;

/// <summary>
///     The account of the current account scope. the account scope factory
///     sets it when the scope is created, so account-scoped services can rely on <see cref="AccountId" />.
/// </summary>
public sealed class AccountContext
{
    private Guid? _accountId;

    /// <summary>The logged-in account id. Throws when used outside an account scope.</summary>
    public Guid AccountId =>
        _accountId ?? throw new InvalidOperationException("No account is active in this scope.");

    public void SetAccount(Guid accountId)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("Account id cannot be empty.", nameof(accountId));
        if (_accountId is { } current && current != accountId)
            throw new InvalidOperationException("An account scope cannot switch to a different account.");

        _accountId = accountId;
    }
}
