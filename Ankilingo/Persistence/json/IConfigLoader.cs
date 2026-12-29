namespace Ankilingo.Services.Config;

public interface IConfigLoader<T> where T : new()
{
    T Load();
}
