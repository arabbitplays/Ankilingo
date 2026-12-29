using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;
using Ankilingo.Models.notes;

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
        CreatedAt = createdAt ?? DateTimeOffset.Now;
    }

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

    public void UpdateCardsForNote(Note note)
    {
        foreach (Card card in _reviewQueue)
            if (card.NoteId == note.Id) note.ApplyTo(card);

        foreach (Card card in _untouchedQueue)
            if (card.NoteId == note.Id) note.ApplyTo(card);

        foreach (Card card in _learningQueue)
            if (card.NoteId == note.Id) note.ApplyTo(card);
    }

    public void RemoveNote(Guid noteId, bool removeCurrent)
    {
        int removedReview = RemoveMatching(_reviewQueue, noteId);
        int removedUntouched = RemoveMatching(_untouchedQueue, noteId);
        int learningBefore = _learningQueue.Count;
        _learningQueue.RemoveAll(card => card.NoteId == noteId);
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

    private static int RemoveMatching(Queue<Card> queue, Guid noteId)
    {
        int removed = 0;
        int count = queue.Count;
        for (int i = 0; i < count; i++)
        {
            Card card = queue.Dequeue();
            if (card.NoteId == noteId) removed++;
            else queue.Enqueue(card);
        }

        return removed;
    }
}
