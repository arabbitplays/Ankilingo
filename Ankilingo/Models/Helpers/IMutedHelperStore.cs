using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Helpers;

public interface IMutedHelperStore
{
    IReadOnlySet<string> ReadMutedHelpers(Guid accountId);
    bool IsMuted(Guid accountId, string helperId);
    void AddMutedHelper(Guid accountId, string helperId);
}
