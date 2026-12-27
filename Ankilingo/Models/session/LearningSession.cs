using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;

namespace Ankilingo.Models.session;

public class LearningSession
{
    private readonly List<Card> _learningQueue = new();
    private readonly Queue<Card> _reviewQueue;
    private readonly Queue<Card> _untouchedQueue;

    public LearningSession(List<Card> reviewCards, List<Card> untouchedCards, DateTimeOffset? createdAt = null)
    {
        _reviewQueue = new Queue<Card>(reviewCards);
        _untouchedQueue = new Queue<Card>(untouchedCards);
        InitialReviewCount = _reviewQueue.Count;
        InitialUntouchedCount = _untouchedQueue.Count;
        CreatedAt = createdAt ?? DateTimeOffset.UtcNow;
    }

    public DateTimeOffset CreatedAt { get; }

    public DateOnly CreatedDate =>
        DateOnly.FromDateTime((CreatedAt - TimeSpan.FromHours(SessionService.DayStartHour)).DateTime);

    public int InitialReviewCount { get; }
    public int InitialUntouchedCount { get; }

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
}