using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.Quests;

/// <summary>Holds all available quests and picks random quests for a weekly selection.</summary>
public sealed class QuestRepository
{
    private readonly Quest[] _quests;
    private readonly Random _random;

    public QuestRepository(IEnumerable<Quest> quests, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(quests);

        _quests = quests.ToArray();
        if (_quests.Any(quest => quest is null))
            throw new ArgumentException("Quests cannot contain null entries.", nameof(quests));

        string? duplicateId = _quests
            .GroupBy(quest => quest.Id)
            .FirstOrDefault(group => group.Count() > 1)
            ?.Key.ToString();
        if (duplicateId is not null)
            throw new ArgumentException($"Quest id '{duplicateId}' is not unique.", nameof(quests));

        _random = random ?? Random.Shared;
    }

    public IReadOnlyList<Quest> Quests => _quests;

    public IReadOnlyList<Quest> PickThree() => PickRandom(3);

    public IReadOnlyList<Quest> PickRandom(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count), count, "Count cannot be negative.");

        if (count > _quests.Length)
            throw new ArgumentOutOfRangeException(nameof(count), count, "Not enough quests available.");

        var pool = _quests.ToArray();
        for (int i = 0; i < count; i++)
        {
            int index = _random.Next(i, pool.Length);
            (pool[i], pool[index]) = (pool[index], pool[i]);
        }

        return pool.Take(count).ToArray();
    }

    public Quest? FindById(Guid id) => _quests.FirstOrDefault(quest => quest.Id == id);
}
