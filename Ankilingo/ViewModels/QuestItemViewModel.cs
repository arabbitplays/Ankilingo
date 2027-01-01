using System;
using System.Windows.Input;
using Ankilingo.Models.Quests;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

/// <summary>View model for a single weekly quest row in the account view.</summary>
public sealed class QuestItemViewModel : ViewModelBase
{
    private readonly Action<QuestItemViewModel> _claimReward;

    public QuestItemViewModel(QuestInstance instance, Action<QuestItemViewModel> claimReward)
    {
        Instance = instance ?? throw new ArgumentNullException(nameof(instance));
        _claimReward = claimReward ?? throw new ArgumentNullException(nameof(claimReward));
        ClaimCommand = new RelayCommand(Claim, () => CanClaimReward);
    }

    public QuestInstance Instance { get; }
    public ICommand ClaimCommand { get; }

    public string DisplayName => Instance.Quest.DisplayName;
    public string Description => Instance.Quest.Description;
    public string RewardDisplay => $"{Instance.Reward.Coins} Marx";
    public int Progress => Instance.Progress;
    public int Goal => Instance.Goal;
    public int ProgressForDisplay => Math.Min(Progress, Goal);
    public string ProgressDisplay => $"{ProgressForDisplay} / {Goal}";
    public bool IsStandardSession => Instance.Quest.Category == QuestCategory.StandardSession;
    public bool IsMatchingSession => Instance.Quest.Category == QuestCategory.MatchingSession;
    public bool IsHardMode => Instance.Quest.Category == QuestCategory.HardMode;
    public bool IsFinished => Instance.Finished();
    public bool RewardClaimed => Instance.RewardClaimed;
    public bool CanClaimReward => Instance.CanClaimReward;

    public string StatusText => RewardClaimed
        ? "Claimed"
        : CanClaimReward
            ? "Claim reward"
            : "In progress";

    private void Claim()
    {
        if (!CanClaimReward)
        {
            return;
        }

        _claimReward(this);
    }
}
