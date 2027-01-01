using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Modes.Standard;

/// <summary>The queue a card was picked for when its standard session started.</summary>
public enum StandardSessionCardKind
{
    Review,
    Untouched
}

/// <summary>Where a card of a standard session is now.</summary>
public enum StandardSessionCardStatus
{
    /// <summary>Not answered yet, still in the queue it was picked for.</summary>
    Pending,

    /// <summary>Answered, and coming back later in the session.</summary>
    Learning,

    /// <summary>Left the session.</summary>
    Completed
}

public sealed record StoredStandardSessionCard(
    Guid CardId,
    StandardSessionCardKind Kind,
    StandardSessionCardStatus Status);

/// <summary>
///     A standard session of one account in one collection on one day. Cards are listed in
///     queue order.
/// </summary>
public sealed record StoredStandardSession(
    Guid CollectionId,
    DateOnly Date,
    DateTimeOffset CreatedAt,
    int CardsAnswered,
    int CompletedCards,
    int Lapses,
    bool Finished,
    IReadOnlyList<StoredStandardSessionCard> Cards);

/// <summary>
///     Stores started standard sessions, so each account gets one session per collection and day,
///     also across collection switches and restarts.
/// </summary>
public interface IStandardSessionStore
{
    StoredStandardSession? Read(Guid accountId, Guid collectionId, DateOnly date);

    /// <summary>Stores the session, replacing the stored one, and drops the account's sessions of earlier days.</summary>
    void Save(Guid accountId, StoredStandardSession session);
}
