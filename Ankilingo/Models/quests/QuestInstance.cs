using System;
using Ankilingo.Models.events;

namespace Ankilingo.Models.quests;

/// <summary>A quest selected for the current week together with its progress.</summary>
public sealed class QuestInstance
{
    public QuestInstance(Quest quest, int progress = 0, bool rewardClaimed = false)
    {
        Quest = quest ?? throw new ArgumentNullException(nameof(quest));
        if (progress < 0)
            throw new ArgumentOutOfRangeException(nameof(progress), progress, "Quest progress cannot be negative.");

        Progress = progress;
        RewardClaimed = rewardClaimed;
    }

    public Quest Quest { get; }
    public Guid QuestId => Quest.Id;
    public int Progress { get; private set; }
    public bool RewardClaimed { get; private set; }
    public int Goal => Quest.Goal;
    public QuestReward Reward => Quest.Reward;
    public bool IsFinished => Finished();
    public bool CanClaimReward => Finished() && !RewardClaimed;

    public void HandleEvent(EventMessage eventMessage)
    {
        ArgumentNullException.ThrowIfNull(eventMessage);
        int newProgress = Quest.HandleEvent(eventMessage, Progress);
        if (newProgress < 0)
            throw new InvalidOperationException("Quest handler returned negative progress.");

        Progress = newProgress;
    }

    public bool Finished() => Progress >= Quest.Goal;

    public QuestReward GetReward() => Quest.Reward;

    public bool ClaimReward()
    {
        if (!CanClaimReward)
        {
            return false;
        }

        RewardClaimed = true;
        return true;
    }
}
