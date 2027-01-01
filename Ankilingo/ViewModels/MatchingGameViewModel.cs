using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.matching;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NLog;

namespace Ankilingo.ViewModels;

public sealed partial class MatchingSlotViewModel : ObservableObject
{
    private readonly Action<MatchingSlotViewModel> _onSelect;

    public MatchingSlotViewModel(int index, bool isFront, Action<MatchingSlotViewModel> onSelect)
    {
        Index = index;
        IsFront = isFront;
        Shortcut = isFront
            ? (index + 1).ToString()
            : ((index + 6) % 10).ToString(); // 6,7,8,9,0
        _onSelect = onSelect;
        SelectCommand = new RelayCommand(() => _onSelect(this));
    }

    public int Index { get; }
    public bool IsFront { get; }
    public string Shortcut { get; }
    public IRelayCommand SelectCommand { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCard))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    private Guid? _cardId;

    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _displayedIsSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayedIsEmpty))]
    private bool _displayedHasCard;

    [ObservableProperty]
    private string _displayedText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    private bool _isTransitioning;

    public void CopyStateFrom(MatchingSlotViewModel other)
    {
        CardId = other.CardId;
        Text = other.Text;
        IsSelected = other.IsSelected;
    }

    public bool HasCard => CardId.HasValue;
    public bool IsEmpty => !HasCard;
    public bool DisplayedIsEmpty => !DisplayedHasCard;
    public bool CanInteract => HasCard && !IsTransitioning;

    public void SetCard(MatchingOption option)
    {
        CardId = option.CardId;
        Text = FirstLine(option.Text);
        IsSelected = false;
        SyncDisplayFromLogical();
    }

    public void UpdateText(string text)
    {
        Text = text;
        if (!IsTransitioning)
        {
            DisplayedText = text;
        }
    }

    public void Clear()
    {
        CardId = null;
        Text = string.Empty;
        IsSelected = false;
        SyncDisplayFromLogical();
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (!IsTransitioning)
        {
            DisplayedIsSelected = value;
        }
    }

    /// <summary>Copies the logical slot state to the presentation state after a transition finishes.</summary>
    public void SyncDisplayFromLogical()
    {
        DisplayedHasCard = HasCard;
        DisplayedText = Text;
        DisplayedIsSelected = IsSelected;
    }

    /// <summary>Keeps the previous presentation visible while a match animation is running.</summary>
    public void RestoreDisplay(bool hasCard, string text, bool isSelected)
    {
        DisplayedHasCard = hasCard;
        DisplayedText = text;
        DisplayedIsSelected = isSelected;
    }

    /// <summary>
    /// Matching shows only the first non-empty line of a card so options stay compact.
    /// </summary>
    public static string FirstLine(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        foreach (string line in text.Split(['\r', '\n'], StringSplitOptions.None))
        {
            string trimmed = line.Trim();
            if (trimmed.Length > 0)
            {
                return trimmed;
            }
        }

        return string.Empty;
    }
}

public sealed record MatchingPairTransition(
    MatchingSlotViewModel Front,
    MatchingSlotViewModel Back,
    IReadOnlyList<MatchingSlotViewModel> RefilledSlots);

public partial class MatchingGameViewModel : ViewModelBase
{
    private const int SmolderingStreakThreshold = 10;
    private const int IgnitingStreakThreshold = 20;
    private const int BurningStreakThreshold = 30;
    private const int BlazingStreakThreshold = 40;

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly MatchingRunner? _runner;
    private readonly Action? _onFinished;
    private readonly Action? _onCancelled;
    private readonly bool _debugMode;
    private MatchingSlotViewModel? _selectedFront;
    private MatchingSlotViewModel? _selectedBack;
    private bool _finished;

    public MatchingGameViewModel()
    {
        FrontSlots = [];
        BackSlots = [];
        RemainingTimeText = "00:00";
    }

    public MatchingGameViewModel(
        MatchingRunner runner,
        Action onFinished,
        Action? onCancelled = null,
        ProgramOptions? options = null)
    {
        _runner = runner;
        _onFinished = onFinished;
        _onCancelled = onCancelled;
        _debugMode = options?.Debug ?? false;

        FrontSlots = CreateSlots(runner.FrontSlots.Count, isFront: true);
        BackSlots = CreateSlots(runner.BackSlots.Count, isFront: false);
        SyncSlots();
        UpdateClock();
        UpdateStats();
    }

    public event Action? Finished;
    public event Action<MatchingPairTransition>? MatchedPairAnimationRequested;
    public event Action<MatchingSlotViewModel, MatchingSlotViewModel>? WrongMatchAnimationRequested;

    public IReadOnlyList<MatchingSlotViewModel> FrontSlots { get; }
    public IReadOnlyList<MatchingSlotViewModel> BackSlots { get; }

    [ObservableProperty]
    private string _remainingTimeText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MatchesText))]
    private int _matchedCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalPairsText))]
    private int _totalPairs;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HighscoreText))]
    private int _highscore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentStreakText))]
    [NotifyPropertyChangedFor(nameof(CurrentStreakBorderSource))]
    private int _currentStreak;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentStreakBorderSource))]
    private bool _isCharredStreak;

    public bool ShowTotalPairs => _debugMode;
    public string MatchesText => MatchedCount.ToString();
    public string TotalPairsText => TotalPairs.ToString();
    public string HighscoreText => Highscore.ToString();
    public string CurrentStreakText => CurrentStreak.ToString();
    public string CurrentStreakBorderSource => CurrentStreak switch
    {
        >= BlazingStreakThreshold => "avares://Ankilingo/Assets/Borders/blazing_border.png",
        >= BurningStreakThreshold => "avares://Ankilingo/Assets/Borders/burning_border.png",
        >= IgnitingStreakThreshold => "avares://Ankilingo/Assets/Borders/igniting_border.png",
        >= SmolderingStreakThreshold => "avares://Ankilingo/Assets/Borders/smoldering_border.png",
        _ => IsCharredStreak 
            ? "avares://Ankilingo/Assets/Borders/charred_border.png"
            : "avares://Ankilingo/Assets/Borders/dormant_border.png"
    };

    [RelayCommand]
    private void GoBack()
    {
        Cancel();
        _onCancelled?.Invoke();
    }

    /// <summary>
    ///     Reloads the visible slots after the session runner was synchronized. Finishing
    ///     from a background refresh is deferred until the view becomes active again.
    /// </summary>
    public void Refresh(bool isActive = true)
    {
        if (_runner is null || _finished)
            return;

        if (_selectedFront is { HasCard: false })
        {
            _selectedFront = null;
        }

        if (_selectedBack is { HasCard: false })
        {
            _selectedBack = null;
        }

        SyncSlots();
        if (isActive && _runner.IsFinished())
        {
            Finish();
        }
    }

    public void Cancel()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        Logger.Info(
            "Matching session canceled: {0}/{1} pairs matched, {2} mistakes, {3} correct streak.",
            _runner?.MatchedCount ?? 0,
            _runner?.TotalPairs ?? 0,
            _runner?.Mistakes ?? 0,
            _runner?.CurrentStreak ?? 0);
        Finished?.Invoke();
    }

    public void SelectFrontSlot(int index)
    {
        if ((uint)index < (uint)FrontSlots.Count)
        {
            Select(FrontSlots[index]);
        }
    }

    public void SelectBackSlot(int index)
    {
        if ((uint)index < (uint)BackSlots.Count)
        {
            Select(BackSlots[index]);
        }
    }

    /// <summary>Refreshes the clock from the runner and finishes the game on timeout.</summary>
    public void Tick()
    {
        if (_runner is null || _finished)
        {
            return;
        }

        UpdateClock();
        if (_runner.IsFinished())
        {
            Finish();
        }
    }

    private IReadOnlyList<MatchingSlotViewModel> CreateSlots(int count, bool isFront)
    {
        var slots = new MatchingSlotViewModel[count];
        for (int i = 0; i < count; i++)
        {
            slots[i] = new MatchingSlotViewModel(i, isFront, Select);
        }

        return slots;
    }

    private void Select(MatchingSlotViewModel slot)
    {
        if (_runner is null || _finished || !slot.CanInteract)
        {
            return;
        }

        if (slot.IsFront)
        {
            ToggleSelection(slot, ref _selectedFront);
        }
        else
        {
            ToggleSelection(slot, ref _selectedBack);
        }

        if (_selectedFront is not null && _selectedBack is not null)
        {
            EvaluateMatch();
        }
    }

    private static void ToggleSelection(MatchingSlotViewModel slot, ref MatchingSlotViewModel? selected)
    {
        if (ReferenceEquals(selected, slot))
        {
            slot.IsSelected = false;
            selected = null;
            return;
        }

        if (selected is not null)
        {
            selected.IsSelected = false;
        }

        selected = slot;
        slot.IsSelected = true;
    }

    private void EvaluateMatch()
    {
        MatchingSlotViewModel front = _selectedFront!;
        MatchingSlotViewModel back = _selectedBack!;
        Guid frontId = front.CardId!.Value;
        Guid backId = back.CardId!.Value;

        bool displayedFrontHasCard = front.DisplayedHasCard;
        string displayedFrontText = front.DisplayedText;
        bool displayedFrontSelected = front.DisplayedIsSelected;
        bool displayedBackHasCard = back.DisplayedHasCard;
        string displayedBackText = back.DisplayedText;
        bool displayedBackSelected = back.DisplayedIsSelected;

        MatchingResult result = _runner!.Match(frontId, backId);
        UpdateStats();

        front.IsSelected = false;
        back.IsSelected = false;
        _selectedFront = null;
        _selectedBack = null;

        if (result == MatchingResult.Wrong)
        {
            WrongMatchAnimationRequested?.Invoke(front, back);
        }

        if (result == MatchingResult.Correct || result == MatchingResult.Finished)
        {
            var refilledSlots = new List<MatchingSlotViewModel>();
            CollectRefilledSlots(FrontSlots, _runner.FrontSlots, front, back, refilledSlots);
            CollectRefilledSlots(BackSlots, _runner.BackSlots, front, back, refilledSlots);

            // Keep grid steady: clear matched slots, then fill with any replacements.
            front.Clear();
            back.Clear();
            SyncSlots();

            if (result == MatchingResult.Correct)
            {
                // Keep the matched button visible while the view animates the shine and fade-out.
                front.RestoreDisplay(displayedFrontHasCard, displayedFrontText, displayedFrontSelected);
                back.RestoreDisplay(displayedBackHasCard, displayedBackText, displayedBackSelected);
                MatchedPairAnimationRequested?.Invoke(
                    new MatchingPairTransition(front, back, refilledSlots));
            }
        }

        if (_runner.IsFinished())
        {
            Finish();
        }
    }

    private static void CollectRefilledSlots(
        IReadOnlyList<MatchingSlotViewModel> viewModelSlots,
        IReadOnlyList<MatchingOption?> runnerSlots,
        MatchingSlotViewModel matchedFront,
        MatchingSlotViewModel matchedBack,
        List<MatchingSlotViewModel> refilled)
    {
        for (int i = 0; i < viewModelSlots.Count && i < runnerSlots.Count; i++)
        {
            MatchingSlotViewModel slot = viewModelSlots[i];
            if (ReferenceEquals(slot, matchedFront) || ReferenceEquals(slot, matchedBack))
            {
                continue;
            }

            MatchingOption? option = runnerSlots[i];
            if (option is null)
            {
                continue;
            }

            if (slot.CardId != option.CardId)
            {
                refilled.Add(slot);
            }
        }
    }

    private void SyncSlots()
    {
        if (_runner is null)
        {
            return;
        }

        SyncSide(FrontSlots, _runner.FrontSlots);
        SyncSide(BackSlots, _runner.BackSlots);
        UpdateClock();
        UpdateStats();
    }

    private void UpdateStats()
    {
        if (_runner is null)
        {
            return;
        }

        MatchedCount = _runner.MatchedCount;
        TotalPairs = _runner.TotalPairs;
        if (_runner.Highscore > Highscore)
        {
            Highscore = _runner.Highscore;
        }

        var nextStreak = _runner.CurrentStreak;
        if (CurrentStreak >= BurningStreakThreshold)
        {
            IsCharredStreak = true;
        }

        CurrentStreak = nextStreak;
    }

    private void UpdateClock()
    {
        if (_runner is null)
        {
            return;
        }

        RemainingTimeText = FormatTime(_runner.RemainingTime);
    }

    private static string FormatTime(TimeSpan remaining) =>
        $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";

    private static void SyncSide(IReadOnlyList<MatchingSlotViewModel> slots, IReadOnlyList<MatchingOption?> source)
    {
        for (int i = 0; i < slots.Count && i < source.Count; i++)
        {
            MatchingOption? option = source[i];
            MatchingSlotViewModel slot = slots[i];
            if (option is null)
            {
                if (slot.HasCard)
                {
                    slot.Clear();
                }

                continue;
            }

            if (slot.CardId != option.CardId)
            {
                slot.SetCard(option);
                continue;
            }

            string text = MatchingSlotViewModel.FirstLine(option.Text);
            if (!string.Equals(slot.Text, text, StringComparison.Ordinal))
            {
                slot.UpdateText(text);
            }
        }
    }

    private void Finish()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        Finished?.Invoke();
        _onFinished?.Invoke();
    }
}
