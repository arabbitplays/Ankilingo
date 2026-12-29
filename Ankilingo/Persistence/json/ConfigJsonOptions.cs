using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ankilingo.Services.Config;

internal static class ConfigJsonOptions
{
    public static readonly JsonSerializerOptions Default = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };
}
