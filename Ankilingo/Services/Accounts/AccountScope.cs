using System;
using Ankilingo.Models.accounts;
using Ankilingo.Models.events;
using Ankilingo.Models.quests;
using Ankilingo.Models.session;
using Ankilingo.Services.events;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo.Services.Accounts;

/// <summary>
///     A DI scope for one logged-in account. Services resolved from it work on that account's
///     data, such as its card progress, without passing the account around.
/// </summary>
public sealed class AccountScope : IDisposable
{
    private readonly IServiceScope _scope;

    internal AccountScope(IServiceScope scope, Guid accountId)
    {
        _scope = scope ?? throw new ArgumentNullException(nameof(scope));
        AccountId = accountId;
    }

    public Guid AccountId { get; }

    public IServiceProvider Services => _scope.ServiceProvider;

    public T GetRequiredService<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    public void Dispose() => _scope.Dispose();
}

public interface IAccountScopeFactory
{
    /// <summary>Logs <paramref name="accountId" /> in: opens its scope and starts its background services.</summary>
    AccountScope CreateScope(Guid accountId);
}

public sealed class AccountScopeFactory : IAccountScopeFactory
{
    private readonly IServiceScopeFactory _scopeFactory;

    public AccountScopeFactory(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    }

    public AccountScope CreateScope(Guid accountId)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("Account id cannot be empty.", nameof(accountId));

        IServiceScope scope = _scopeFactory.CreateScope();
        try
        {
            IServiceProvider services = scope.ServiceProvider;
            services.GetRequiredService<AccountContext>().SetAccount(accountId);
            services.GetRequiredService<EventLogger>().Subscribe(services.GetRequiredService<EventMessageQueue>());
            services.GetRequiredService<SessionUpdater>();
            services.GetRequiredService<QuestService>().GetOrCreateCurrentInstances();
            return new AccountScope(scope, accountId);
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }
}
