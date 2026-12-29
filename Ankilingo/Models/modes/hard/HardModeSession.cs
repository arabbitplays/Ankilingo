using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.cards;
using Ankilingo.Models.notes;

namespace Ankilingo.Models.hard;

public class HardModeSession
{
    private readonly List<Card> _cards;
    private readonly Queue<HardModePrompt> _queue = new();
    private readonly Random _random;

    public HardModeSession(
        IEnumerable<Card> cards,
        Random? random = null,
        DateTimeOffset? createdAt = null)
    {
        ArgumentNullException.ThrowIfNull(cards);

        var cardList = cards.ToList();
        if (cardList.Count == 0)
            throw new ArgumentException("A hard mode session needs at least one card.", nameof(cards));

        if (cardList.Any(card => card is null))
            throw new ArgumentException("Cards cannot contain null entries.", nameof(cards));

        if (cardList.Select(card => card.Id).Distinct().Count() != cardList.Count)
            throw new ArgumentException("Hard mode session cards must have distinct ids.", nameof(cards));

        _cards = cardList;
        InitialCardCount = cardList.Count;
        _random = random ?? Random.Shared;
        CreatedAt = createdAt ?? DateTimeOffset.Now;

        foreach (Card card in cardList)
        {
            _queue.Enqueue(new HardModePrompt(card, NextJob()));
        }
    }

    public DateTimeOffset CreatedAt { get; }
    public IReadOnlyList<Card> Cards => _cards;
    public int InitialCardCount { get; private set; }
    public int RemainingCount => _queue.Count;
    public bool IsComplete => _queue.Count == 0;

    public HardModePrompt? DequeueNextPrompt()
    {
        return _queue.Count > 0 ? _queue.Dequeue() : null;
    }

    public void Requeue(Card card, HardModeJob previousJob)
    {
        ArgumentNullException.ThrowIfNull(card);
        _queue.Enqueue(new HardModePrompt(card, NextDifferentJob(previousJob)));
    }

    public void UpdateCardsForNote(Note note)
    {
        foreach (Card card in _cards)
            if (card.NoteId == note.Id) note.ApplyTo(card);
    }

    public void RemoveNote(Guid noteId, bool removeCurrent)
    {
        int removedQueued = 0;
        int count = _queue.Count;
        for (int i = 0; i < count; i++)
        {
            HardModePrompt prompt = _queue.Dequeue();
            if (prompt.Card.NoteId == noteId) removedQueued++;
            else _queue.Enqueue(prompt);
        }

        _cards.RemoveAll(card => card.NoteId == noteId);
        InitialCardCount = Math.Max(0, InitialCardCount - removedQueued - (removeCurrent ? 1 : 0));
    }

    private HardModeJob NextJob()
    {
        int jobCount = Enum.GetValues<HardModeJob>().Length;
        return (HardModeJob)_random.Next(jobCount);
    }

    private HardModeJob NextDifferentJob(HardModeJob previousJob)
    {
        int jobCount = Enum.GetValues<HardModeJob>().Length;
        int offset = _random.Next(1, jobCount);
        return (HardModeJob)(((int)previousJob + offset) % jobCount);
    }
}
