using System;
using System.Collections.Generic;
using Ankilingo.Models.backlog;

namespace Ankilingo.Models.session;

public class SessionRunner
{
    public const int DailyGoalCardCount = 30;

    private static readonly TimeSpan LearningThreshold = TimeSpan.FromHours(1);

    private readonly LearningSession _session;
    private readonly ProgressService _progressService;
    private readonly CardService _cardService;
    private readonly TimeProvider _timeProvider;
    private readonly int _newCardInterval;

    private int _correctlyAnsweredSinceNewCard;

    public SessionRunner(
        LearningSession session,
        ProgressService progressService,
        CardService cardService,
        TimeProvider? timeProvider = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _progressService = progressService ?? throw new ArgumentNullException(nameof(progressService));
        _cardService = cardService ?? throw new ArgumentNullException(nameof(cardService));
        _timeProvider = timeProvider ?? TimeProvider.System;

        // how many card have to be correctly answered, before an untouched card is shown
        _newCardInterval = _session.InitialUntouchedCount > 0
            ? Math.Max(1, _session.InitialReviewCount / _session.InitialUntouchedCount / 2)
            : int.MaxValue;
    }

    public int CorrectlyAnswered { get; private set; }
    public int CardsAnswered { get; private set; }

    public int ReviewCount => _session.ReviewCount;
    public int UntouchedCount => _session.UntouchedCount;
    public int LearningCount => _session.LearningCount;

    public Dictionary<ProgressUpdate, TimeSpan> GetTimeSpanOptions(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return _progressService.GetTimeSpanOptions(card.Progress);
    }

    public void AnswerCard(Card card, ProgressUpdate update)
    {
        ArgumentNullException.ThrowIfNull(card);
        CardsAnswered++;

        Progress newProgress = _progressService.UpdateProgress(card.Progress, update);
        DateTimeOffset dueUtc = _progressService.GetDueUtc(newProgress);
        Card updatedCard = card.WithProgress(newProgress, dueUtc);

        _cardService.UpsertCard(updatedCard);
        _session.RemoveFromLearningQueue(card);

        if (dueUtc < _timeProvider.GetUtcNow() + LearningThreshold)
        {
            _session.AddToLearningQueue(updatedCard);
        }
        else
        {
            // increase correctly answered counter
            CorrectlyAnswered++;
            _correctlyAnsweredSinceNewCard++;
        }
    }

    public bool IsFinished()
    {
        return _session.IsComplete;
    }

    public Card PickNewCard()
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();

        Card? nextLearningCard = _session.PeekLearningCard();
        if (nextLearningCard is not null && nextLearningCard.DueUtc <= now)
        {
            // when the due time of the learning queue front card is in the past, return this one
            return _session.DequeueLearningCard()!;
        }

        if (_correctlyAnsweredSinceNewCard >= _newCardInterval)
        {
            Card? untouchedCard = _session.DequeueUntouchedCard();
            if (untouchedCard is not null)
            {
                _correctlyAnsweredSinceNewCard = 0;
                return untouchedCard;
            }
        }

        Card? reviewCard = _session.DequeueReviewCard();
        if (reviewCard is not null)
        {
            return reviewCard;
        }

        Card? remainingUntouchedCard = _session.DequeueUntouchedCard();
        if (remainingUntouchedCard is not null)
        {
            _correctlyAnsweredSinceNewCard = 0;
            return remainingUntouchedCard;
        }

        Card? remainingLearningCard = _session.DequeueLearningCard();
        if (remainingLearningCard is not null)
        {
            return remainingLearningCard;
        }

        throw new InvalidOperationException("No card available although the learning session is not finished.");
    }
}
