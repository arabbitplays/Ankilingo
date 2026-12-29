using System;
using System.Collections.Generic;

namespace Ankilingo.Models.quests;

public sealed record StoredQuestInstance(Guid QuestId, int Progress, bool RewardClaimed = false);

public interface IQuestStore
{
    IReadOnlyList<StoredQuestInstance> ReadWeek(DateOnly weekStart);
    void SaveWeek(DateOnly weekStart, IReadOnlyList<StoredQuestInstance> instances);
}
