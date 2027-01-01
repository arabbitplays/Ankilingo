using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Helpers;
using Ankilingo.Models.Highscores;
using Ankilingo.Models.Modes;
using Ankilingo.Models.Modes.Hard;
using Ankilingo.Models.Modes.Matching;
using Ankilingo.Models.Modes.Session;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Quests;
using Ankilingo.Models.Scheduling;
using Ankilingo.Services.Accounts;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo.Tests;

/// <summary>Builds the production application graph with isolated deterministic test dependencies.</summary>
internal static class TestServiceConfig
{
    /// <param name="accountId">The logged-in account; a new one unless given.</param>
    public static CollectionService CreateCollectionService(
        InMemoryStores stores,
        EventMessageQueue? eventQueue = null,
        Guid? accountId = null) =>
        new(stores, stores, stores, stores, eventQueue ?? new EventMessageQueue(), stores, stores,
            TestAccounts.Context(accountId ?? Guid.NewGuid()));

    public static NoteService CreateNoteService(InMemoryStores stores, EventMessageQueue? eventQueue = null)
    {
        eventQueue ??= new EventMessageQueue();
        return new NoteService(stores, stores, stores, eventQueue, CreateCollectionService(stores, eventQueue), stores);
    }

    public static DeckService CreateDeckService(InMemoryStores stores, EventMessageQueue? eventQueue = null)
    {
        eventQueue ??= new EventMessageQueue();
        return new DeckService(stores, stores, stores, eventQueue, CreateCollectionService(stores, eventQueue), stores);
    }

    public static AnkiImporter CreateImporter(
        InMemoryStores stores,
        AnkiIdMapper? idMapper = null,
        EventMessageQueue? eventQueue = null)
    {
        idMapper ??= new AnkiIdMapper(stores);
        return new AnkiImporter(
            new AnkiImportLoader(),
            new AnkiImportMapper(new ProgressService(), idMapper),
            new ImportCommitter(stores, stores, stores, eventQueue ?? new EventMessageQueue(), stores),
            idMapper);
    }

    public static CsvImporter CreateCsvImporter(InMemoryStores stores, EventMessageQueue? eventQueue = null) =>
        new(
            new CsvImportMapper(new ProgressService(), stores, stores),
            new ImportCommitter(stores, stores, stores, eventQueue ?? new EventMessageQueue(), stores));

    public static StandardModeService CreateSessionService(
        CollectionService collectionService,
        ProgressService progressService,
        CardService cardService,
        TimeProvider timeProvider,
        InMemoryStores stores,
        ProgramOptions? options = null,
        EventMessageQueue? eventQueue = null,
        SessionRegistry? sessionRegistry = null,
        AccountService? accountService = null)
    {
        eventQueue ??= new EventMessageQueue();
        accountService ??= TestAccounts.Register(stores, clock: timeProvider);
        return new StandardModeService(
            collectionService,
            progressService,
            cardService,
            timeProvider,
            eventQueue,
            new SessionRewardService(accountService, eventQueue),
            options ?? new ProgramOptions(),
            sessionRegistry ?? new SessionRegistry(),
            stores,
            TestAccounts.Context(accountService.GetAccount()!.Id));
    }

    public static MatchingService CreateMatchingService(
        CollectionService collectionService,
        TimeProvider timeProvider,
        Random random,
        InMemoryStores stores,
        EventMessageQueue? eventQueue = null,
        SessionRegistry? sessionRegistry = null,
        AccountService? accountService = null)
    {
        eventQueue ??= new EventMessageQueue();
        accountService ??= TestAccounts.Register(stores, clock: timeProvider);
        return new MatchingService(
            collectionService,
            timeProvider,
            random,
            eventQueue,
            new SessionRewardService(accountService, eventQueue),
            new HighscoreService(stores, accountService, collectionService),
            sessionRegistry ?? new SessionRegistry());
    }

    public static HardModeService CreateHardModeService(
        CollectionService collectionService,
        Random random,
        InMemoryStores stores,
        EventMessageQueue? eventQueue = null,
        SessionRegistry? sessionRegistry = null)
    {
        eventQueue ??= new EventMessageQueue();
        return new HardModeService(
            collectionService,
            random,
            eventQueue,
            new SessionRewardService(TestAccounts.Register(stores), eventQueue),
            sessionRegistry ?? new SessionRegistry());
    }

    public static (EventMessageQueue Queue, SessionRegistry Registry, SessionUpdater Updater) CreateEventPipeline(
        InMemoryStores stores)
    {
        var queue = new EventMessageQueue();
        var registry = new SessionRegistry();
        var collectionService = CreateCollectionService(stores, queue);
        return (queue, registry, new SessionUpdater(queue, registry, collectionService));
    }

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
        services.AddSingleton<ICollectionStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<IStandardSessionStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<ISelectedCollectionStore>(provider => provider.GetRequiredService<InMemoryStores>());
        services.AddSingleton<IUnitOfWork>(provider => provider.GetRequiredService<InMemoryStores>());

        ServiceConfig.AddApplicationServices(
            services,
            new ProgramOptions(),
            new FixedTimeProvider(now),
            () => new Random(randomSeed + 101),
            () => new Random(randomSeed + 202),
            () => new Random(randomSeed + 303));

        return ServiceConfig.BuildProvider(services);
    }

    /// <summary>Stores <paramref name="account" /> and logs it in, as the app does at startup.</summary>
    public static AccountScope LogIn(IServiceProvider provider, Account account)
    {
        provider.GetRequiredService<IAccountStore>().Upsert(account);
        return provider.GetRequiredService<IAccountScopeFactory>().CreateScope(account.Id);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
