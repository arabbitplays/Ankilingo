using System;
using System.IO;
using System.Text.Json;
using NLog;

namespace Ankilingo.Persistence.Json;

public class JsonReadonlyConfigLoader<T> : IConfigLoader<T> where T : new()
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly string _filePath;

    public JsonReadonlyConfigLoader(string relativePath)
    {
        _filePath = Path.Combine(AppContext.BaseDirectory, relativePath);
    }

    public T Load()
    {
        if (!File.Exists(_filePath))
        {
            Logger.Error("Shipped config missing at {0}.", _filePath);
            return new T();
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<T>(json, ConfigJsonOptions.Default) ?? new T();
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to load config from {0}.", _filePath);
            return new T();
        }
    }
}
