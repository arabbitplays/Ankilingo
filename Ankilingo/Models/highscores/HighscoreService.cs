using System;
using Ankilingo.Models.accounts;

namespace Ankilingo.Models.highscores;

/// <summary>Reads and records account highscores for individual games.</summary>
public sealed class HighscoreService
{
    public const string MatchingGameId = "matching";

    private readonly IHighscoreStore _highscoreStore;
    private readonly AccountService _accountService;

    public HighscoreService(IHighscoreStore highscoreStore, AccountService accountService)
    {
        _highscoreStore = highscoreStore ?? throw new ArgumentNullException(nameof(highscoreStore));
        _accountService = accountService ?? throw new ArgumentNullException(nameof(accountService));
    }

    public int GetHighscore(string gameId)
    {
        ValidateGameId(gameId);
        Account? account = _accountService.GetAccount();
        return account is null ? 0 : _highscoreStore.Read(account.Id, gameId);
    }

    public int GetMatchingHighscore() => GetHighscore(MatchingGameId);

    /// <summary>Stores the score if it beats the current highscore and returns the resulting highscore.</summary>
    public int RecordHighscore(string gameId, int score)
    {
        ValidateGameId(gameId);
        if (score < 0) throw new ArgumentOutOfRangeException(nameof(score), score, "Highscore cannot be negative.");

        Account? account = _accountService.GetAccount();
        if (account is null)
        {
            return 0;
        }

        int current = _highscoreStore.Read(account.Id, gameId);
        if (score <= current)
        {
            return current;
        }

        _highscoreStore.Upsert(account.Id, gameId, score);
        return score;
    }

    public int RecordMatchingHighscore(int score) => RecordHighscore(MatchingGameId, score);

    private static void ValidateGameId(string gameId)
    {
        if (string.IsNullOrWhiteSpace(gameId))
        {
            throw new ArgumentException("Game id cannot be empty.", nameof(gameId));
        }
    }
}
