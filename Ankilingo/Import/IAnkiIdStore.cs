using System;
using System.Collections.Generic;

namespace Ankilingo.Import;

public interface IAnkiIdStore
{
    Dictionary<string, Guid> ReadAll();
    void Add(string ankiId, Guid guid);
}