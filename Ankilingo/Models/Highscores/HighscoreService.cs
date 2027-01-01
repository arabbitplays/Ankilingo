using System;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Collections;

namespace Ankilingo.Models.Highscores;

/// <summary>Reads and records account highscores for individual games within a collection.</summary>
public sealed class HighscoreService
{
    public const string MatchingGameId = "matching";

    private readonly IHighscoreStore _highscoreStore;
    private readonly AccountService _accountService;
    private readonly CollectionService? _collectionService;

    public HighscoreService(IHighscoreStore highscoreStore, AccountService accountService)
        : this(highscoreStore, accountService, collectionService: null)
    {
    }

    public HighscoreService(
        IHighscoreStore highscoreStore,
        AccountService accountService,
        CollectionService? collectionService)
    {
        _highscoreStore = highscoreStore ?? throw new ArgumentNullException(nameof(highscoreStore));
        _accountService = accountService ?? throw new ArgumentNullException(nameof(accountService));
        _collectionService = collectionService;
    }

    private Guid CurrentCollectionId => _collectionService?.CurrentCollectionId ?? Collection.DefaultId;

    public int GetHighscore(string gameId) => GetHighscore(CurrentCollectionId, gameId);

    public int GetHighscore(Guid collectionId, string gameId)
    {
        ValidateCollectionId(collectionId);
        ValidateGameId(gameId);
        Account? account = _accountService.GetAccount();
        return account is null ? 0 : _highscoreStore.Read(account.Id, collectionId, gameId);
    }

    public int GetMatchingHighscore() => GetHighscore(MatchingGameId);

    public int GetMatchingHighscore(Guid collectionId) => GetHighscore(collectionId, MatchingGameId);

    /// <summary>Stores the score if it beats the current highscore and returns the resulting highscore.</summary>
    public int RecordHighscore(string gameId, int score) => RecordHighscore(CurrentCollectionId, gameId, score);

    public int RecordHighscore(Guid collectionId, string gameId, int score)
    {
        ValidateCollectionId(collectionId);
        ValidateGameId(gameId);
        if (score < 0) throw new ArgumentOutOfRangeException(nameof(score), score, "Highscore cannot be negative.");

        Account? account = _accountService.GetAccount();
        if (account is null)
        {
            return 0;
        }

        int current = _highscoreStore.Read(account.Id, collectionId, gameId);
        if (score <= current)
        {
            return current;
        }

        _highscoreStore.Upsert(account.Id, collectionId, gameId, score);
        return score;
    }

    public int RecordMatchingHighscore(int score) => RecordHighscore(MatchingGameId, score);

    public int RecordMatchingHighscore(Guid collectionId, int score) =>
        RecordHighscore(collectionId, MatchingGameId, score);

    private static void ValidateCollectionId(Guid collectionId)
    {
        if (collectionId == Guid.Empty)
        {
            throw new ArgumentException("Collection id cannot be empty.", nameof(collectionId));
        }
    }

    private static void ValidateGameId(string gameId)
    {
        if (string.IsNullOrWhiteSpace(gameId))
        {
            throw new ArgumentException("Game id cannot be empty.", nameof(gameId));
        }
    }
}
