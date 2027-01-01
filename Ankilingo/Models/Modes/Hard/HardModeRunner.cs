using System;
using System.Collections.Generic;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;

namespace Ankilingo.Models.Modes.Hard;

/// <summary>
///     Runs a hard mode session. The user self-reports whether they completed the job;
///     a false answer requeues the card with a different job. Card progress is never touched.
/// </summary>
public class HardModeRunner
{
    private readonly EventMessageQueue? _eventQueue;
    private readonly Func<int>? _onFinish;
    private readonly HardModeSession _session;
    private HardModePrompt? _currentPrompt;
    private bool _onFinishInvoked;

    public HardModeRunner(
        HardModeSession session,
        EventMessageQueue? eventQueue = null,
        Func<int>? onFinish = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _eventQueue = eventQueue;
        _onFinish = onFinish;
    }

    public int CardsAnswered { get; private set; }
    public int CompletedCards { get; private set; }
    public int FalseAnswers { get; private set; }
    public int RewardCoinsGranted { get; private set; }
    public int TotalCards => _session.InitialCardCount;
    public int RemainingCount => _session.RemainingCount;
    public HardModePrompt? CurrentPrompt => _currentPrompt;

    public HardModePrompt PickNewCard()
    {
        if (_currentPrompt is not null) return _currentPrompt;

        HardModePrompt? prompt = _session.DequeueNextPrompt();
        if (prompt is not null)
        {
            _currentPrompt = prompt;
            return prompt;
        }

        throw new InvalidOperationException("No card available although the hard mode session is not finished.");
    }

    public void AnswerCard(HardModePrompt prompt, HardModeAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        if (!Enum.IsDefined(answer))
            throw new ArgumentOutOfRangeException(nameof(answer), answer, "Unknown hard mode answer.");

        if (_currentPrompt?.Card.Id == prompt.Card.Id)
        {
            _currentPrompt = null;
        }

        CardsAnswered++;
        if (answer == HardModeAnswer.False)
        {
            FalseAnswers++;
            _session.Requeue(prompt.Card, prompt.Job);
            return;
        }

        CompletedCards++;
        _eventQueue?.Publish(new HardModeCardCompleted());
        FinishIfComplete();
    }

    /// <summary>Refreshes content of cards that are already part of this session.</summary>
    public void UpdateCards(IEnumerable<Card> updatedCards)
    {
        ArgumentNullException.ThrowIfNull(updatedCards);
        foreach (Card updated in updatedCards)
        {
            if (_currentPrompt?.Card.Id == updated.Id)
                _currentPrompt.Card.UpdateContent(updated.Frontside, updated.Backside, updated.Notes);
        }

        _session.UpdateCards(updatedCards);
    }

    /// <summary>
    ///     Removes deleted cards from the session. Returns true when the currently shown
    ///     prompt was among them.
    /// </summary>
    public bool RemoveCards(IReadOnlyCollection<Guid> cardIds)
    {
        if (cardIds.Count == 0)
            return false;

        var removedIds = new HashSet<Guid>(cardIds);
        bool currentRemoved = _currentPrompt is not null && removedIds.Contains(_currentPrompt.Card.Id);
        if (currentRemoved)
            _currentPrompt = null;

        _session.RemoveCards(removedIds, currentRemoved);
        FinishIfComplete();
        return currentRemoved;
    }

    /// <summary>
    ///     Finishes the session once no prompt is left, whether the last card was answered or
    ///     deleted. Publishes the finish event and grants the reward exactly once.
    /// </summary>
    private void FinishIfComplete()
    {
        if (_onFinishInvoked || !IsFinished())
            return;

        _onFinishInvoked = true;
        _eventQueue?.Publish(new HardModeSessionFinished(CompletedCards, FalseAnswers));
        RewardCoinsGranted = _onFinish?.Invoke() ?? 0;
    }

    public bool IsFinished()
    {
        return _session.IsComplete && _currentPrompt is null;
    }
}
