using System;
using Ankilingo.Models.Cards;

namespace Ankilingo.Models.Modes.Session;

/// <summary>
///     A mode service that keeps its currently live sessions in sync with persisted
///     card changes published through the event queue.
/// </summary>
public interface ISessionSynchronizer
{
    /// <summary>Removes a card from every currently live session that contains it.</summary>
    void DeleteCard(Guid cardId);

    /// <summary>Refreshes the content of an existing card in every currently live session.</summary>
    void EditCard(Card card);
}
