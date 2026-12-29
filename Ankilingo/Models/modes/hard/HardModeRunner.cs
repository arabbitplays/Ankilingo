using System;
using Ankilingo.Models.events;
using Ankilingo.Models.notes;

namespace Ankilingo.Models.hard;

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
        if (IsFinished() && !_onFinishInvoked)
        {
            _onFinishInvoked = true;
            _eventQueue?.Publish(new HardModeSessionFinished(CompletedCards, FalseAnswers));
            RewardCoinsGranted = _onFinish?.Invoke() ?? 0;
        }
    }

    public void UpdateCardsForNote(Note note)
    {
        if (_currentPrompt is not null)
            note.ApplyTo(_currentPrompt.Card);
        _session.UpdateCardsForNote(note);
    }

    public void RemoveNote(Guid noteId)
    {
        bool removeCurrent = _currentPrompt?.Card.NoteId == noteId;
        if (removeCurrent) _currentPrompt = null;
        _session.RemoveNote(noteId, removeCurrent);
    }

    public bool IsFinished()
    {
        return _session.IsComplete && _currentPrompt is null;
    }
}
