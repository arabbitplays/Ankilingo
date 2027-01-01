using System;
using System.Collections.Generic;
using System.IO;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Helpers;
using Ankilingo.Models.Helpers.Dtos;
using Ankilingo.Models.Highscores;
using Ankilingo.Models.Modes;
using Ankilingo.Models.Modes.Hard;
using Ankilingo.Models.Modes.Matching;
using Ankilingo.Models.Modes.Session;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Quests;
using Ankilingo.Models.Scheduling;
using Ankilingo.Models.Shopping;
using Ankilingo.Persistence;
using Ankilingo.Persistence.Json;
using Ankilingo.Services.Accounts;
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

        services.AddSingleton(_ =>
        {
            var database = new SqliteDatabase(dbPath);
            database.Initialize();
            return database;
        });
        services.AddSingleton<IUnitOfWork>(provider => provider.GetRequiredService<SqliteDatabase>());
        services.AddSingleton<ICollectionStore, CollectionStore>();
        services.AddSingleton<ISelectedCollectionStore, SelectedCollectionStore>();
        services.AddSingleton<IAccountStore, AccountStore>();
        services.AddSingleton<ICardContentStore, CardStore>();
        services.AddSingleton<ICardProgressStore, CardProgressStore>();
        services.AddScoped<ICardStore, AccountCardStore>();
        services.AddSingleton<INoteStore, NoteStore>();
        services.AddSingleton<ISharedDeckStore, DeckStore>();
        services.AddSingleton<IDeckUnlockStore, DeckUnlockStore>();
        services.AddScoped<IDeckStore, AccountDeckStore>();
        services.AddSingleton<IAnkiIdStore, AnkiIdStore>();
        services.AddSingleton<IMutedHelperStore, HelperStore>();
        services.AddSingleton<IQuestStore, QuestStore>();
        services.AddSingleton<IHighscoreStore, HighscoreStore>();
        services.AddSingleton<IStandardSessionStore, StandardSessionStore>();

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
        services.AddScoped<AnkiImporter>();
        services.AddScoped<CsvImportMapper>();
        services.AddScoped<CsvImporter>();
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
