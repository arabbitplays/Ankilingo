using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Helpers.Dtos;
using Ankilingo.Persistence.Json;

namespace Ankilingo.Models.Helpers;

public class HelperRepository
{
    public IReadOnlyList<Helper> Helpers { get; }

    public HelperRepository(
        IConfigLoader<List<HelperDto>> helperLoader,
        HelperFactory factory)
    {
        Helpers = (helperLoader.Load() ?? [])
            .Select(factory.CreateHelper)
            .ToList();
    }

    public Helper? GetById(string id) => Helpers.FirstOrDefault(h => h.Id == id);
}
