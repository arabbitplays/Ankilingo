using System;
using System.IO;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.matching;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Models.session;
using Ankilingo.Util;
using Ankilingo.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo;

public static class ServiceConfig
{
    public static ServiceProvider BuildServices(ProgramOptions? options = null)
    {
        var services = new ServiceCollection();

        services.AddSingleton(options ?? new ProgramOptions());

        string dbPath = GetDatabasePath();

        services.AddSingleton<ICardStore>(_ =>
        {
            var store = new CardStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<INoteStore>(_ =>
        {
            var store = new NoteStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<IDeckStore>(_ =>
        {
            var store = new DeckStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<IAnkiIdStore>(_ =>
        {
            var store = new AnkiIdStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<IAccountStore>(_ =>
        {
            var store = new AccountStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<AnkiIdMapper>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<CardService>();
        services.AddSingleton<NoteService>();
        services.AddSingleton<AccountService>();
        services.AddSingleton<ShoppingService>();
        services.AddSingleton<ProgressService>();
        services.AddSingleton<Collection>();
        services.AddSingleton<CollectionService>();
        services.AddSingleton<SessionService>();
        services.AddSingleton<MatchingService>();
        services.AddSingleton<AnkiImportLoader>();
        services.AddSingleton<AnkiImportMapper>();
        services.AddSingleton<ImportCommitter>();
        services.AddSingleton<AnkiImporter>(provider => new AnkiImporter(
            provider.GetRequiredService<AnkiImportLoader>(),
            provider.GetRequiredService<AnkiImportMapper>(),
            provider.GetRequiredService<ImportCommitter>(),
            provider.GetRequiredService<AnkiIdMapper>()));
        services.AddTransient<MainViewModel>();

        return services.BuildServiceProvider();
    }

    private static string GetDatabasePath() => Path.Combine(PathUtil.GetAppDataPath(), "ankilingo.db");
}
