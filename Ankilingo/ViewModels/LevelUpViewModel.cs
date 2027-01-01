using System;
using System.Collections.Generic;
using Ankilingo.Models.Progression;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

/// <summary>State for the animated level-up overlay.</summary>
public partial class LevelUpViewModel : ViewModelBase
{
    public event Action? Dismissed;

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial bool IsAnimationComplete { get; private set; }

    [ObservableProperty]
    public partial int FinalLevel { get; private set; } = 1;

    [ObservableProperty]
    public partial double FinalProgressPercent { get; private set; }

    [ObservableProperty]
    public partial string GainText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GainAmountText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsDoubleXp { get; private set; }

    [ObservableProperty]
    public partial string BoostBonusText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasBoostBonus { get; private set; }

    [ObservableProperty]
    public partial string ProgressText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ProgressNumbers { get; private set; } = string.Empty;

    public IReadOnlyList<LevelUpStep> Sequence { get; private set; } = [];

    public void Show(XpAwardResult reward)
    {
        ArgumentNullException.ThrowIfNull(reward);

        if (IsVisible)
        {
            IsVisible = false;
        }

        Sequence = LevelUpSequencePlanner.Plan(reward.PreviousXp, reward.NewXp);
        LevelProgress finalProgress = LevelProgression.GetProgress(reward.NewXp);

        FinalLevel = finalProgress.Level;
        FinalProgressPercent = finalProgress.Fraction * 100d;
        IsDoubleXp = reward.IsDoubleXp;
        GainText = $"+{reward.DisplayBaseXp} XP";
        GainAmountText = $"+{reward.DisplayBaseXp}";
        int bonusHours = reward.DoubleXpHoursAdded > 0
            ? reward.DoubleXpHoursAdded
            : Math.Max(0, reward.LevelsGained) * (int)LevelProgression.LevelUpDoubleXpBonus.TotalHours;
        HasBoostBonus = bonusHours > 0;
        BoostBonusText = bonusHours > 0 ? $"⚡ +{bonusHours}h Double" : string.Empty;
        ProgressText = $"{finalProgress.XpIntoLevel} / {finalProgress.XpForNextLevel} XP";
        ProgressNumbers = $"{finalProgress.XpIntoLevel} / {finalProgress.XpForNextLevel}";
        IsAnimationComplete = false;
        IsVisible = true;
    }

    public void SnapToFinal()
    {
        IsAnimationComplete = true;
    }

    [RelayCommand]
    public void Dismiss()
    {
        if (!IsVisible)
        {
            return;
        }

        IsVisible = false;
        Dismissed?.Invoke();
    }
}
