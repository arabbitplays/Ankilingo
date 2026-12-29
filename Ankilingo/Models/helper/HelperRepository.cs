using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.helper;
using Ankilingo.Services.Config;

namespace Ankilingo.Services.Helper;

public class HelperRepository
{
    public IReadOnlyList<Models.helper.Helper> Helpers { get; }

    public HelperRepository(
        IConfigLoader<List<HelperDto>> helperLoader,
        HelperFactory factory)
    {
        Helpers = (helperLoader.Load() ?? [])
            .Select(factory.CreateHelper)
            .ToList();
    }

    public Models.helper.Helper? GetById(string id) => Helpers.FirstOrDefault(h => h.Id == id);
}
