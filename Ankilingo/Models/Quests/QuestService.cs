using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Events;
using NLog;

namespace Ankilingo.Models.Quests;

/// <summary>Manages the logged-in account's weekly quest selection, persistence and event forwarding.</summary>
public sealed class QuestService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    public const int QuestsPerWeek = 3;

    private readonly AccountContext _accountContext;
    private readonly QuestRepository _repository;
    private readonly IQuestStore _questStore;
    private readonly TimeProvider _timeProvider;
    private List<QuestInstance> _currentInstances = [];
    private DateOnly? _loadedWeek;

    public QuestService(
        QuestRepository repository,
        IQuestStore questStore,
        TimeProvider timeProvider,
        EventMessageQueue eventMessageQueue,
        AccountContext accountContext)
    {
        _accountContext = accountContext ?? throw new ArgumentNullException(nameof(accountContext));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _questStore = questStore ?? throw new ArgumentNullException(nameof(questStore));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        EventHandler = new QuestEventHandler(
            eventMessageQueue,
            GetCurrentInstances,
            PersistCurrentWeek);
    }

    public QuestEventHandler EventHandler { get; }

    public DateOnly CurrentDate => LocalDay.GetDate(_timeProvider.GetLocalNow());
    public DateOnly CurrentWeekStart => GetWeekStart(CurrentDate);
    public DateOnly CurrentWeekEnd => CurrentWeekStart.AddDays(6);
    public DateOnly CurrentWeekResetDate => CurrentWeekStart.AddDays(7);
    public int DaysUntilReset => CurrentWeekResetDate.DayNumber - CurrentDate.DayNumber;

    public IReadOnlyList<Quest> PickNewQuests() => _repository.PickThree();

    public IReadOnlyList<Quest> PickNewQuests(int count) => _repository.PickRandom(count);

    public IReadOnlyList<QuestInstance> CreateQuestInstances(IEnumerable<Quest> quests)
    {
        ArgumentNullException.ThrowIfNull(quests);

        Quest[] selected = quests.ToArray();
        if (selected.Any(quest => quest is null))
            throw new ArgumentException("Quests cannot contain null entries.", nameof(quests));

        if (selected.Select(quest => quest.Id).Distinct().Count() != selected.Length)
            throw new ArgumentException("Quest selection cannot contain duplicates.", nameof(quests));

        _loadedWeek = CurrentWeekStart;
        _currentInstances = selected.Select(quest => new QuestInstance(quest)).ToList();
        PersistCurrentWeek();
        return _currentInstances.ToArray();
    }

    public IReadOnlyList<QuestInstance> GetCurrentInstances()
    {
        EnsureCurrentWeekLoaded();
        return _currentInstances.ToArray();
    }

    public IReadOnlyList<QuestInstance> GetOrCreateCurrentInstances()
    {
        EnsureCurrentWeekLoaded();
        if (_currentInstances.Count == 0)
        {
            return CreateQuestInstances(PickNewQuests());
        }

        return _currentInstances.ToArray();
    }

    public QuestReward? ClaimReward(QuestInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        EnsureCurrentWeekLoaded();

        QuestInstance? current = _currentInstances.FirstOrDefault(item => item.QuestId == instance.QuestId);
        if (current is null || !current.ClaimReward())
        {
            return null;
        }

        PersistCurrentWeek();
        return current.Reward;
    }

    private void EnsureCurrentWeekLoaded()
    {
        DateOnly week = CurrentWeekStart;
        if (_loadedWeek == week)
        {
            return;
        }

        _loadedWeek = week;
        var loaded = new List<QuestInstance>();
        foreach (StoredQuestInstance stored in _questStore.ReadWeek(_accountContext.AccountId, week))
        {
            Quest? quest = _repository.FindById(stored.QuestId);
            if (quest is null)
            {
                Logger.Warn("Saved quest '{0}' is not available anymore and was skipped.", stored.QuestId);
                continue;
            }

            loaded.Add(new QuestInstance(quest, stored.Progress, stored.RewardClaimed));
        }

        _currentInstances = loaded;
    }

    private void PersistCurrentWeek()
    {
        DateOnly week = _loadedWeek ?? CurrentWeekStart;
        StoredQuestInstance[] records = _currentInstances
            .Select(instance => new StoredQuestInstance(instance.QuestId, instance.Progress, instance.RewardClaimed))
            .ToArray();
        _questStore.SaveWeek(_accountContext.AccountId, week, records);
    }

    private static DateOnly GetWeekStart(DateOnly date)
    {
        int daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysSinceMonday);
    }
}
