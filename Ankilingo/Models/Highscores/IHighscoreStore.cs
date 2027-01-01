using System;
using Ankilingo.Models.Collections;

namespace Ankilingo.Models.Highscores;

/// <summary>Stores the best score per account, collection and game id.</summary>
public interface IHighscoreStore
{
    int Read(Guid accountId, Guid collectionId, string gameId);
    void Upsert(Guid accountId, Guid collectionId, string gameId, int highscore);

    int Read(Guid accountId, string gameId) => Read(accountId, Collection.DefaultId, gameId);
    void Upsert(Guid accountId, string gameId, int highscore) =>
        Upsert(accountId, Collection.DefaultId, gameId, highscore);
}
