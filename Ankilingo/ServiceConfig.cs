using System;
using System.Collections.Generic;
using System.IO;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.events;
using Ankilingo.Models.helper;
using Ankilingo.Models.hard;
using Ankilingo.Models.matching;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Models.quests;
using Ankilingo.Models.session;
using Ankilingo.Models.shop;
using Ankilingo.Persistence;
using Ankilingo.Services.Config;
using Ankilingo.Services.events;
using Ankilingo.Services.Helper;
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

        services.AddSingleton<IMutedHelperStore>(_ =>
        {
            var store = new HelperStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<IQuestStore>(_ =>
        {
            var store = new QuestStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<AnkiIdMapper>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<EventMessageQueue>();
        services.AddSingleton<EventLogger>();
        services.AddSingleton<CardService>();
        services.AddSingleton<NoteService>();
        services.AddSingleton<AccountService>();
        services.AddSingleton<ShoppingService>();
        services.AddSingleton<ShopFactory>();
        services.AddSingleton<ProgressService>();
        services.AddSingleton<Collection>();
        services.AddSingleton<CollectionService>();
        services.AddSingleton<SessionRewardService>();
        services.AddSingleton<SessionService>();
        services.AddSingleton<MatchingService>();
        services.AddSingleton<HardModeService>();
        services.AddSingleton<QuestFactory>();
        services.AddSingleton(provider =>
            provider.GetRequiredService<QuestFactory>().CreateRepository());
        services.AddSingleton<QuestService>();

        services.AddSingleton<IConfigLoader<List<HelperDto>>>(
            _ => new JsonReadonlyConfigLoader<List<HelperDto>>(
                Path.Combine("Assets", "Helper", "helperTexts.json")));
        services.AddSingleton<HelperFactory>();
        services.AddSingleton<HelperRepository>();
        services.AddSingleton<GlobalHelperState>();
        services.AddSingleton<HelperService>();
        services.AddSingleton(provider => new Lazy<HelperService>(provider.GetRequiredService<HelperService>));

        services.AddSingleton<AnkiImportLoader>();
        services.AddSingleton<AnkiImportMapper>();
        services.AddSingleton<ImportCommitter>();
        services.AddSingleton<AnkiImporter>(provider => new AnkiImporter(
            provider.GetRequiredService<AnkiImportLoader>(),
            provider.GetRequiredService<AnkiImportMapper>(),
            provider.GetRequiredService<ImportCommitter>(),
            provider.GetRequiredService<AnkiIdMapper>()));
        services.AddTransient<MainViewModel>();

        ServiceProvider provider = services.BuildServiceProvider();
        EventMessageQueue eventQueue = provider.GetRequiredService<EventMessageQueue>();
        provider.GetRequiredService<EventLogger>().Subscribe(eventQueue);
        provider.GetRequiredService<QuestService>().GetOrCreateCurrentInstances();
        return provider;
    }

    private static string GetDatabasePath() => Path.Combine(PathUtil.GetAppDataPath(), "ankilingo.db");
}
