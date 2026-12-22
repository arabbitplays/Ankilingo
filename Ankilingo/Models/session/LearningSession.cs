using System;
using System.Collections.Generic;

namespace Ankilingo.Models.session;

public class LearningSession
{
    public int Lapses { get; private set; }

    private readonly Queue<Card> _reviewQueue;
    private readonly Queue<Card> _untouchedQueue;
    private readonly List<Card> _learningQueue = new();

    public LearningSession(List<Card> reviewCards, List<Card> untouchedCards)
    {
        _reviewQueue = new Queue<Card>(reviewCards);
        _untouchedQueue = new Queue<Card>(untouchedCards);
    }

    public int ReviewCount => _reviewQueue.Count;
    public int UntouchedCount => _untouchedQueue.Count;
    public int LearningCount => _learningQueue.Count;
    public bool IsComplete => _reviewQueue.Count == 0 && _untouchedQueue.Count == 0 && _learningQueue.Count == 0;

    public Card? NextCard()
    {
        if (_reviewQueue.Count > 0)
        {
            return _reviewQueue.Dequeue();
        }

        if (_untouchedQueue.Count > 0)
        {
            return _untouchedQueue.Dequeue();
        }

        return _learningQueue.Count > 0 ? _learningQueue[0] : null;
    }

    public void CompleteCard(Card card, ProgressState resultingState)
    {
        if (resultingState == ProgressState.NEW)
        {
            if (!_learningQueue.Contains(card))
            {
                _learningQueue.Add(card);
            }

            Lapses++;
            return;
        }

        _learningQueue.Remove(card);
    }
}
