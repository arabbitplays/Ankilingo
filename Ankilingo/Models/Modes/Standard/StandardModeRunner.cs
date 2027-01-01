using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Models.Modes.Standard;

public class StandardModeRunner
{
    public const int DailyGoalCardCount = 30;
    public const int CompletionCoinReward = SessionRewardService.StandardSessionCompletionCoins;

    private static readonly TimeSpan LearningThreshold = TimeSpan.FromHours(1);
    private readonly CardService _cardService;
    private readonly EventMessageQueue? _eventQueue;
    private readonly int _newCardInterval;
    private readonly Func<int>? _onFinish;
    private readonly ProgressService _progressService;

    private readonly StandardModeSession _modeSession;
    private readonly TimeProvider _timeProvider;

    private readonly Action<StandardModeRunner>? _onChanged;

    private int _completedSinceNewCard;
    private bool _onFinishInvoked;
    private Card? _currentCard;
    private bool _currentCardIsLearning;

    /// <param name="onChanged">
    ///     Called after an answer or a removal changed which cards are left, so the session can
    ///     be stored.
    /// </param>
    /// <param name="restoredState">The counters of a stored session that is continued.</param>
    public StandardModeRunner(
        StandardModeSession modeSession,
        ProgressService progressService,
        CardService cardService,
        TimeProvider? timeProvider = null,
        Func<int>? onFinish = null,
        EventMessageQueue? eventQueue = null,
        Action<StandardModeRunner>? onChanged = null,
        StoredStandardSession? restoredState = null)
    {
        _modeSession = modeSession ?? throw new ArgumentNullException(nameof(modeSession));
        _progressService = progressService ?? throw new ArgumentNullException(nameof(progressService));
        _cardService = cardService ?? throw new ArgumentNullException(nameof(cardService));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _onFinish = onFinish;
        _eventQueue = eventQueue;
        _onChanged = onChanged;
        if (restoredState is not null)
        {
            CardsAnswered = restoredState.CardsAnswered;
            CompletedCards = restoredState.CompletedCards;
            Lapses = restoredState.Lapses;
            // A finished session already published its finish event and granted its reward.
            _onFinishInvoked = restoredState.Finished;
        }

        // how many card have to be correctly answered, before an untouched card is shown
        _newCardInterval = _modeSession.InitialUntouchedCount > 0
            ? Math.Max(1, _modeSession.InitialReviewCount / _modeSession.InitialUntouchedCount / 2)
            : int.MaxValue;
    }

    public int CardsAnswered { get; private set; }
    public int CompletedCards { get; private set; }
    public int Lapses { get; private set; }
    public int RewardCoinsGranted { get; private set; }
    public int TotalCards => _modeSession.InitialReviewCount + _modeSession.InitialUntouchedCount;

    public int ReviewCount => _modeSession.ReviewCount;
    public int UntouchedCount => _modeSession.UntouchedCount;
    public int LearningCount => _modeSession.LearningCount;
    public Card? CurrentCard => _currentCard;

    public Dictionary<ProgressUpdate, TimeSpan> GetTimeSpanOptions(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return _progressService.GetTimeSpanOptions(card.Progress);
    }

    public void AnswerCard(Card card, ProgressUpdate update)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (_currentCard?.Id == card.Id)
        {
            _currentCard = null;
        }

        CardsAnswered++;

        var newProgress = _progressService.UpdateProgress(card.Progress, update);
        var dueUtc = _progressService.GetDueUtc(newProgress);
        var updatedCard = card.WithProgress(newProgress, dueUtc);
        
        if (update == ProgressUpdate.RESET)
        {
            updatedCard = updatedCard.WithLapses(updatedCard.Lapses + 1);
            Lapses++;
        }

        _cardService.UpsertCard(updatedCard);
        _modeSession.RemoveFromLearningQueue(card);

        if (dueUtc < _timeProvider.GetUtcNow() + LearningThreshold)
        {
            _modeSession.AddToLearningQueue(updatedCard);
        }
        else
        {
            // the card is completed and leaves the session
            CompletedCards++;
            _completedSinceNewCard++;
            _eventQueue?.Publish(new StandardCardCompleted());
        }

        FinishIfComplete();
        _onChanged?.Invoke(this);
    }

    /// <summary>Whether every card has left the session, including the one currently shown.</summary>
    public bool IsFinished()
    {
        return _modeSession.IsComplete && _currentCard is null;
    }

    public Card PickNewCard()
    {
        if (_currentCard is not null) return _currentCard;

        var now = _timeProvider.GetUtcNow();

        var nextLearningCard = _modeSession.PeekLearningCard();
        if (nextLearningCard is not null && nextLearningCard.DueUtc <= now)
            // when the due time of the learning queue front card is in the past, return this one
            return HoldCurrentCard(_modeSession.DequeueLearningCard()!, isLearning: true);

        if (_completedSinceNewCard >= _newCardInterval)
        {
            var untouchedCard = _modeSession.DequeueUntouchedCard();
            if (untouchedCard is not null)
            {
                _completedSinceNewCard = 0;
                return HoldCurrentCard(untouchedCard);
            }
        }

        var reviewCard = _modeSession.DequeueReviewCard();
        if (reviewCard is not null) return HoldCurrentCard(reviewCard);

        var remainingUntouchedCard = _modeSession.DequeueUntouchedCard();
        if (remainingUntouchedCard is not null)
        {
            _completedSinceNewCard = 0;
            return HoldCurrentCard(remainingUntouchedCard);
        }

        var remainingLearningCard = _modeSession.DequeueLearningCard();
        if (remainingLearningCard is not null) return HoldCurrentCard(remainingLearningCard, isLearning: true);

        throw new InvalidOperationException("No card available although the learning session is not finished.");
    }

    /// <summary>Refreshes content of cards that are already part of this session.</summary>
    public void UpdateCards(IEnumerable<Card> updatedCards)
    {
        ArgumentNullException.ThrowIfNull(updatedCards);
        foreach (Card updated in updatedCards)
        {
            if (_currentCard?.Id == updated.Id)
                _currentCard.UpdateContent(updated.Frontside, updated.Backside, updated.Notes);
        }

        _modeSession.UpdateCards(updatedCards);
    }

    /// <summary>
    ///     Removes deleted cards from the session. Returns true when the currently held
    ///     card was among them.
    /// </summary>
    public bool RemoveCards(IReadOnlyCollection<Guid> cardIds)
    {
        if (cardIds.Count == 0)
            return false;

        var removedIds = new HashSet<Guid>(cardIds);
        bool currentRemoved = _currentCard is not null && removedIds.Contains(_currentCard.Id);
        if (currentRemoved)
            _currentCard = null;

        _modeSession.RemoveCards(removedIds, currentRemoved);
        FinishIfComplete();
        _onChanged?.Invoke(this);
        return currentRemoved;
    }

    /// <summary>
    ///     Finishes the session once its queues are empty, however they got there: by answering
    ///     the last card or by the last cards being deleted or moved out of the session. Publishes
    ///     the finish event and grants the reward exactly once.
    /// </summary>
    private void FinishIfComplete()
    {
        if (_onFinishInvoked || !IsFinished())
            return;

        _onFinishInvoked = true;
        _eventQueue?.Publish(new StandardSessionFinished(CompletedCards, Lapses));
        RewardCoinsGranted = _onFinish?.Invoke() ?? 0;
    }

    private Card HoldCurrentCard(Card card, bool isLearning = false)
    {
        _currentCard = card;
        _currentCardIsLearning = isLearning;
        return card;
    }

    /// <summary>
    ///     The session's state for storing it. The card on screen counts as still queued, so a
    ///     continued session shows it again.
    /// </summary>
    public StoredStandardSession ToStored(Guid collectionId, DateOnly date)
    {
        var cards = new List<StoredStandardSessionCard>();
        var listed = new HashSet<Guid>();
        IReadOnlyDictionary<Guid, StandardSessionCardKind> kinds = _modeSession.CardKinds;

        void Add(Card card, StandardSessionCardStatus status)
        {
            if (kinds.TryGetValue(card.Id, out StandardSessionCardKind kind) && listed.Add(card.Id))
                cards.Add(new StoredStandardSessionCard(card.Id, kind, status));
        }

        if (_currentCard is not null)
            Add(_currentCard, _currentCardIsLearning ? StandardSessionCardStatus.Learning : StandardSessionCardStatus.Pending);
        foreach (Card card in _modeSession.PendingReviewCards) Add(card, StandardSessionCardStatus.Pending);
        foreach (Card card in _modeSession.PendingUntouchedCards) Add(card, StandardSessionCardStatus.Pending);
        foreach (Card card in _modeSession.LearningQueue) Add(card, StandardSessionCardStatus.Learning);
        foreach ((Guid cardId, StandardSessionCardKind kind) in kinds)
        {
            if (listed.Add(cardId))
                cards.Add(new StoredStandardSessionCard(cardId, kind, StandardSessionCardStatus.Completed));
        }

        return new StoredStandardSession(
            collectionId,
            date,
            _modeSession.CreatedAt,
            CardsAnswered,
            CompletedCards,
            Lapses,
            _onFinishInvoked,
            cards);
    }
}
