using Ankilingo.Import;
using Ankilingo.Models.accounts;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.events;
using Ankilingo.Models.helper;
using Ankilingo.Models.hard;
using Ankilingo.Models.highscores;
using Ankilingo.Models.matching;
using Ankilingo.Models.notes;
using Ankilingo.Models.quests;
using Ankilingo.Models.progress;
using Ankilingo.Models.session;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo.Tests;

/// <summary>Builds the production application graph with isolated deterministic test dependencies.</summary>
internal static class TestServiceConfig
{
    public static SessionService CreateSessionService(
        CollectionService collectionService,
        ProgressService progressService,
        CardService cardService,
        TimeProvider timeProvider,
        InMemoryStores stores,
        ProgramOptions? options = null) => new(
        collectionService,
        progressService,
        cardService,
        timeProvider,
        new EventMessageQueue(),
        new SessionRewardService(new AccountService(stores, timeProvider)),
        options);

    public static MatchingService CreateMatchingService(
        CollectionService collectionService,
        TimeProvider timeProvider,
        Random random,
        InMemoryStores stores) => new(
        collectionService,
        timeProvider,
        random,
        new EventMessageQueue(),
        new SessionRewardService(new AccountService(stores, timeProvider)));

    public static HardModeService CreateHardModeService(
        CollectionService collectionService,
        Random random,
        InMemoryStores stores) => new(
        collectionService,
        random,
        new EventMessageQueue(),
        new SessionRewardService(new AccountService(stores)));

    public static ServiceProvider BuildServices(DateTimeOffset now, int randomSeed = 1)
    {
        var services = new ServiceCollection();
        services.AddSingleton<InMemoryStores>();
        services.AddSingleton<ICardStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<INoteStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<IDeckStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<IAnkiIdStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<IAccountStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<IMutedHelperStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<IQuestStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<IHighscoreStore>(provider => provider.GetRequiredService<InMemoryStores>());

        ServiceConfig.AddApplicationServices(
            services,
            new ProgramOptions(),
            new FixedTimeProvider(now),
            () => new Random(randomSeed + 101),
            () => new Random(randomSeed + 202),
            () => new Random(randomSeed + 303));

        return ServiceConfig.BuildProvider(services);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
