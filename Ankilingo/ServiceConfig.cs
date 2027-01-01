using System;
using System.Collections.Generic;
using System.IO;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.decks;
using Ankilingo.Models.events;
using Ankilingo.Models.helper;
using Ankilingo.Models.hard;
using Ankilingo.Models.highscores;
using Ankilingo.Models.matching;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Models.quests;
using Ankilingo.Models.session;
using Ankilingo.Models.shop;
using Ankilingo.Persistence;
using Ankilingo.Services.Accounts;
using Ankilingo.Services.Config;
using Ankilingo.Services.events;
using Ankilingo.Services.Helper;
using Ankilingo.Util;
using Ankilingo.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo;

public static class ServiceConfig
{
    public static ServiceProvider BuildServices(ProgramOptions? options = null, string? databasePath = null)
    {
        var services = new ServiceCollection();

        string dbPath = databasePath ?? GetDatabasePath();

        services.AddSingleton<ICollectionStore>(_ =>
        {
            var store = new CollectionStore(dbPath);
            store.Initialize();
            return store;
        });

        // Accounts must exist before cards: the card store migration copies legacy progress to them.
        services.AddSingleton<IAccountStore>(_ =>
        {
            var store = new AccountStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<ICardContentStore>(provider =>
        {
            provider.GetRequiredService<IAccountStore>();
            var store = new CardStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddSingleton<ICardProgressStore>(provider =>
        {
            provider.GetRequiredService<ICardContentStore>();
            var store = new CardProgressStore(dbPath);
            store.Initialize();
            return store;
        });

        services.AddScoped<ICardStore, AccountCardStore>();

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

        services.AddSingleton<IHighscoreStore>(_ =>
        {
            var store = new HighscoreStore(dbPath);
            store.Initialize();
            return store;
        });

        AddApplicationServices(
            services,
            options ?? new ProgramOptions(),
            TimeProvider.System,
            () => new Random(),
            () => new Random(),
            () => new Random());

        return BuildProvider(services);
    }

    /// <summary>
    ///     Registers the application graph against pre-registered stores. Apart from a few
    ///     account-independent singletons, services are scoped to one logged-in account: resolve
    ///     them from an <see cref="AccountScope" /> created by <see cref="IAccountScopeFactory" />.
    /// </summary>
    public static void AddApplicationServices(
        IServiceCollection services,
        ProgramOptions options,
        TimeProvider timeProvider,
        Func<Random> matchingRandomFactory,
        Func<Random> hardModeRandomFactory,
        Func<Random> questRandomFactory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(matchingRandomFactory);
        ArgumentNullException.ThrowIfNull(hardModeRandomFactory);
        ArgumentNullException.ThrowIfNull(questRandomFactory);

        services.AddSingleton(options);
        services.AddSingleton(timeProvider);
        services.AddSingleton<ProgressService>();
        services.AddSingleton<QuestFactory>();
        services.AddSingleton<IConfigLoader<List<HelperDto>>>(
            _ => new JsonReadonlyConfigLoader<List<HelperDto>>(
                Path.Combine("Assets", "Helper", "helperTexts.json")));
        services.AddSingleton<AccountRegistry>();
        services.AddSingleton<IAccountScopeFactory, AccountScopeFactory>();

        services.AddScoped<AccountContext>();
        services.AddScoped<EventMessageQueue>();
        services.AddScoped<EventLogger>();
        services.AddScoped<Collection>();
        services.AddScoped<AccountService>();
        services.AddScoped<CardService>();
        services.AddScoped<NoteService>();
        services.AddScoped<DeckService>();
        services.AddScoped<CollectionService>();
        services.AddScoped<SessionRewardService>();
        services.AddScoped<HighscoreService>();
        services.AddScoped<ShopFactory>();
        services.AddScoped<SessionRegistry>();
        services.AddScoped<SessionUpdater>();
        services.AddScoped<StandardModeService>();
        services.AddScoped<MatchingService>(provider => new MatchingService(
            provider.GetRequiredService<CollectionService>(),
            provider.GetRequiredService<TimeProvider>(),
            matchingRandomFactory(),
            provider.GetRequiredService<EventMessageQueue>(),
            provider.GetRequiredService<SessionRewardService>(),
            provider.GetRequiredService<HighscoreService>(),
            provider.GetRequiredService<SessionRegistry>()));
        services.AddScoped<HardModeService>(provider => new HardModeService(
            provider.GetRequiredService<CollectionService>(),
            hardModeRandomFactory(),
            provider.GetRequiredService<EventMessageQueue>(),
            provider.GetRequiredService<SessionRewardService>(),
            provider.GetRequiredService<SessionRegistry>()));
        services.AddScoped(provider =>
            provider.GetRequiredService<QuestFactory>().CreateRepository(questRandomFactory()));
        services.AddScoped<QuestService>();

        services.AddScoped<HelperFactory>();
        services.AddScoped<HelperRepository>();
        services.AddScoped<GlobalHelperState>();
        services.AddScoped<HelperService>();
        services.AddScoped(provider => new Lazy<HelperService>(provider.GetRequiredService<HelperService>));

        services.AddScoped<AnkiIdMapper>();
        services.AddScoped<AnkiImportLoader>();
        services.AddScoped<AnkiImportMapper>();
        services.AddScoped<ImportCommitter>();
        services.AddScoped<AnkiImporter>(provider => new AnkiImporter(
            provider.GetRequiredService<AnkiImportLoader>(),
            provider.GetRequiredService<AnkiImportMapper>(),
            provider.GetRequiredService<ImportCommitter>(),
            provider.GetRequiredService<AnkiIdMapper>()));
        services.AddTransient<MainViewModel>();
    }

    /// <summary>Builds the provider after stores and services are registered.</summary>
    public static ServiceProvider BuildProvider(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static string GetDatabasePath() => Path.Combine(PathUtil.GetAppDataPath(), "ankilingo.db");
}
