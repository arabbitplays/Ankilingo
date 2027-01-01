using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Quests;

public sealed record StoredQuestInstance(Guid QuestId, int Progress, bool RewardClaimed = false);

public interface IQuestStore
{
    /// <summary>The quests of <paramref name="accountId" /> for the week starting <paramref name="weekStart" />.</summary>
    IReadOnlyList<StoredQuestInstance> ReadWeek(Guid accountId, DateOnly weekStart);

    /// <summary>Replaces the quests of <paramref name="accountId" /> for that week.</summary>
    void SaveWeek(Guid accountId, DateOnly weekStart, IReadOnlyList<StoredQuestInstance> instances);
}
