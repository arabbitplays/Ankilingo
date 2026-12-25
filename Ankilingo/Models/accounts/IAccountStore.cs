using System;

namespace Ankilingo.Models.accounts;

public interface IAccountStore
{
    Account? Read(Guid id);
    Account[] ReadAll();
    void Upsert(Account account);
    void Delete(Guid id);
}
