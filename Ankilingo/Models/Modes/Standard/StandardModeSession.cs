using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;

namespace Ankilingo.Models.Modes.Standard;

public class StandardModeSession
{
    private readonly Dictionary<Guid, StandardSessionCardKind> _kinds = new();
    private readonly List<Card> _learningQueue = new();
    private readonly Queue<Card> _reviewQueue;
    private readonly Queue<Card> _untouchedQueue;

    public StandardModeSession(List<Card> reviewCards, List<Card> untouchedCards, DateTimeOffset? createdAt = null)
    {
        _reviewQueue = new Queue<Card>(reviewCards);
        _untouchedQueue = new Queue<Card>(untouchedCards);
        foreach (Card card in reviewCards) _kinds[card.Id] = StandardSessionCardKind.Review;
        foreach (Card card in untouchedCards) _kinds[card.Id] = StandardSessionCardKind.Untouched;
        InitialReviewCount = _reviewQueue.Count;
        InitialUntouchedCount = _untouchedQueue.Count;
        CreatedAt = createdAt ?? DateTimeOffset.Now;
    }

    /// <summary>
    ///     Restores a stored session: <paramref name="pendingReviewCards" /> and
    ///     <paramref name="pendingUntouchedCards" /> are still queued, <paramref name="learningCards" />
    ///     come back this session, and <paramref name="completedCards" /> already left it.
    /// </summary>
    public static StandardModeSession Restore(
        DateTimeOffset createdAt,
        IReadOnlyList<Card> pendingReviewCards,
        IReadOnlyList<Card> pendingUntouchedCards,
        IReadOnlyList<(Card Card, StandardSessionCardKind Kind)> learningCards,
        IReadOnlyList<(Guid CardId, StandardSessionCardKind Kind)> completedCards)
    {
        var session = new StandardModeSession([..pendingReviewCards], [..pendingUntouchedCards], createdAt);
        foreach ((Card card, StandardSessionCardKind kind) in learningCards)
        {
            session._kinds[card.Id] = kind;
            session.AddToLearningQueue(card);
        }

        foreach ((Guid cardId, StandardSessionCardKind kind) in completedCards)
            session._kinds[cardId] = kind;

        session.InitialReviewCount = session._kinds.Values.Count(kind => kind == StandardSessionCardKind.Review);
        session.InitialUntouchedCount = session._kinds.Values.Count(kind => kind == StandardSessionCardKind.Untouched);
        return session;
    }

    /// <summary>The queue each card of the session started in, by card id.</summary>
    public IReadOnlyDictionary<Guid, StandardSessionCardKind> CardKinds => _kinds;

    public IEnumerable<Card> PendingReviewCards => _reviewQueue;
    public IEnumerable<Card> PendingUntouchedCards => _untouchedQueue;

    public DateTimeOffset CreatedAt { get; }

    public DateOnly CreatedDate =>
        LocalDay.GetDate(CreatedAt);

    public int InitialReviewCount { get; private set; }
    public int InitialUntouchedCount { get; private set; }

    public int ReviewCount => _reviewQueue.Count;
    public int UntouchedCount => _untouchedQueue.Count;
    public int LearningCount => _learningQueue.Count;
    public bool IsComplete => _reviewQueue.Count == 0 && _untouchedQueue.Count == 0 && _learningQueue.Count == 0;

    /// <summary>Cards coming back again this session, ordered by due time (earliest first).</summary>
    public IReadOnlyList<Card> LearningQueue => _learningQueue;

    public Card? PeekLearningCard()
    {
        return _learningQueue.Count > 0 ? _learningQueue[0] : null;
    }

    public Card? DequeueReviewCard()
    {
        return _reviewQueue.Count > 0 ? _reviewQueue.Dequeue() : null;
    }

    public Card? DequeueUntouchedCard()
    {
        return _untouchedQueue.Count > 0 ? _untouchedQueue.Dequeue() : null;
    }

    public Card? DequeueLearningCard()
    {
        if (_learningQueue.Count == 0) return null;

        var card = _learningQueue[0];
        _learningQueue.RemoveAt(0);
        return card;
    }

    public void AddToLearningQueue(Card card)
    {
        RemoveFromLearningQueue(card);

        var index = _learningQueue.FindIndex(existing => existing.DueUtc > card.DueUtc);
        if (index < 0)
            _learningQueue.Add(card);
        else
            _learningQueue.Insert(index, card);
    }

    public void RemoveFromLearningQueue(Card card)
    {
        _learningQueue.RemoveAll(existing => existing.Id == card.Id);
    }

    /// <summary>Refreshes stored card snapshots in every queue by card id.</summary>
    public void UpdateCards(IEnumerable<Card> updatedCards)
    {
        foreach (Card updated in updatedCards)
        {
            foreach (Card card in _reviewQueue)
                if (card.Id == updated.Id) card.UpdateContent(updated.Frontside, updated.Backside, updated.Notes);

            foreach (Card card in _untouchedQueue)
                if (card.Id == updated.Id) card.UpdateContent(updated.Frontside, updated.Backside, updated.Notes);

            foreach (Card card in _learningQueue)
                if (card.Id == updated.Id) card.UpdateContent(updated.Frontside, updated.Backside, updated.Notes);
        }
    }

    public void RemoveCards(IReadOnlyCollection<Guid> cardIds, bool removeCurrent)
    {
        if (cardIds.Count == 0)
            return;

        var ids = new HashSet<Guid>(cardIds);
        foreach (Guid id in ids)
            _kinds.Remove(id);
        int removedReview = RemoveMatching(_reviewQueue, ids);
        int removedUntouched = RemoveMatching(_untouchedQueue, ids);
        int learningBefore = _learningQueue.Count;
        _learningQueue.RemoveAll(card => ids.Contains(card.Id));
        int removedLearning = learningBefore - _learningQueue.Count;

        InitialReviewCount = Math.Max(0, InitialReviewCount - removedReview);
        InitialUntouchedCount = Math.Max(0, InitialUntouchedCount - removedUntouched);

        int extraRemoved = removedLearning + (removeCurrent ? 1 : 0);
        for (int i = 0; i < extraRemoved; i++)
        {
            if (InitialReviewCount > 0) InitialReviewCount--;
            else if (InitialUntouchedCount > 0) InitialUntouchedCount--;
        }
    }

    private static int RemoveMatching(Queue<Card> queue, HashSet<Guid> cardIds)
    {
        int removed = 0;
        int count = queue.Count;
        for (int i = 0; i < count; i++)
        {
            Card card = queue.Dequeue();
            if (cardIds.Contains(card.Id)) removed++;
            else queue.Enqueue(card);
        }

        return removed;
    }
}
