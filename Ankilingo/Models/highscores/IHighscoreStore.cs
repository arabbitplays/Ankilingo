using System;

namespace Ankilingo.Models.highscores;

/// <summary>Stores the best score per account and game id.</summary>
public interface IHighscoreStore
{
    int Read(Guid accountId, string gameId);
    void Upsert(Guid accountId, string gameId, int highscore);
}
