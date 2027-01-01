namespace Ankilingo.Persistence.Json;

public interface IConfigLoader<T> where T : new()
{
    T Load();
}
