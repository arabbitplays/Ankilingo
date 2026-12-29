using System;
using Ankilingo.Models.events;

namespace Ankilingo.Models.quests;

/// <summary>Definition of a quest that can be picked into a weekly selection.</summary>
public sealed class Quest
{
    public Quest(
        Guid id,
        string displayName,
        string description,
        QuestReward reward,
        int goal,
        Func<EventMessage, int, int> handleEvent,
        QuestCategory category = QuestCategory.StandardSession)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Quest id cannot be empty.", nameof(id));

        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Quest display name cannot be empty.", nameof(displayName));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Quest description cannot be empty.", nameof(description));

        if (goal <= 0)
            throw new ArgumentOutOfRangeException(nameof(goal), goal, "Quest goal must be positive.");

        if (!Enum.IsDefined(category))
            throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown quest category.");

        Id = id;
        DisplayName = displayName.Trim();
        Description = description.Trim();
        Reward = reward ?? throw new ArgumentNullException(nameof(reward));
        Goal = goal;
        HandleEvent = handleEvent ?? throw new ArgumentNullException(nameof(handleEvent));
        Category = category;
    }

    public Guid Id { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public QuestReward Reward { get; }
    public int Goal { get; }
    public Func<EventMessage, int, int> HandleEvent { get; }
    public QuestCategory Category { get; }
}
