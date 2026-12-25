using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.matching;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public sealed partial class MatchingOptionViewModel : ObservableObject
{
    private readonly Action<MatchingOptionViewModel> _onSelect;

    public MatchingOptionViewModel(
        Guid cardId,
        string text,
        bool isFront,
        Action<MatchingOptionViewModel> onSelect)
    {
        CardId = cardId;
        Text = FirstLine(text);
        IsFront = isFront;
        _onSelect = onSelect;
        SelectCommand = new RelayCommand(() => _onSelect(this));
    }

    public Guid CardId { get; }
    public bool IsFront { get; }
    public string Text { get; }
    public IRelayCommand SelectCommand { get; }

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    private bool isMatched;

    /// <summary>
    /// Matching shows only the first non-empty line of a card so options stay compact
    /// and unambiguous.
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

public partial class MatchingGameViewModel : ViewModelBase
{
    private readonly MatchingRunner? _runner;
    private readonly Action? _onFinished;
    private MatchingOptionViewModel? _selectedFront;
    private MatchingOptionViewModel? _selectedBack;
    private bool _finished;

    public MatchingGameViewModel()
    {
        StatusText = "Select a frontside and a backside to match.";
        RemainingTimeText = "00:30";
    }

    public MatchingGameViewModel(MatchingRunner runner, Action onFinished)
    {
        _runner = runner;
        _onFinished = onFinished;
        StatusText = "Select a frontside and a backside to match.";

        FrontOptions = runner.FrontOptions
            .Select(option => new MatchingOptionViewModel(option.CardId, option.Text, true, Select))
            .ToArray();
        BackOptions = runner.BackOptions
            .Select(option => new MatchingOptionViewModel(option.CardId, option.Text, false, Select))
            .ToArray();
        TotalPairs = runner.FrontOptions.Count;
        UpdateClock();
    }

    public event Action? Finished;

    [ObservableProperty]
    private IReadOnlyList<MatchingOptionViewModel> _frontOptions = Array.Empty<MatchingOptionViewModel>();

    [ObservableProperty]
    private IReadOnlyList<MatchingOptionViewModel> _backOptions = Array.Empty<MatchingOptionViewModel>();

    [ObservableProperty]
    private string _remainingTimeText = string.Empty;

    [ObservableProperty]
    private int _matchedCount;

    [ObservableProperty]
    private int _totalPairs;

    [ObservableProperty]
    private int _mistakes;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [RelayCommand]
    private void GoBack() => Finish();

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
            StatusText = "Time's up!";
            Finish();
        }
    }

    private void Select(MatchingOptionViewModel option)
    {
        if (_runner is null || _finished || option.IsMatched)
        {
            return;
        }

        if (option.IsFront)
        {
            if (ReferenceEquals(_selectedFront, option))
            {
                _selectedFront = null;
                option.IsSelected = false;
            }
            else
            {
                if (_selectedFront is not null)
                {
                    _selectedFront.IsSelected = false;
                }

                _selectedFront = option;
                option.IsSelected = true;
            }
        }
        else
        {
            if (ReferenceEquals(_selectedBack, option))
            {
                _selectedBack = null;
                option.IsSelected = false;
            }
            else
            {
                if (_selectedBack is not null)
                {
                    _selectedBack.IsSelected = false;
                }

                _selectedBack = option;
                option.IsSelected = true;
            }
        }

        if (_selectedFront is not null && _selectedBack is not null)
        {
            EvaluateMatch();
        }
        else
        {
            StatusText = _selectedFront is not null
                ? $"Selected: {_selectedFront.Text} — now pick a backside."
                : _selectedBack is not null
                    ? $"Selected: {_selectedBack.Text} — now pick a frontside."
                    : "Select a frontside and a backside to match.";
        }
    }

    private void EvaluateMatch()
    {
        MatchingOptionViewModel front = _selectedFront!;
        MatchingOptionViewModel back = _selectedBack!;
        MatchingResult result = _runner!.Match(front.CardId, back.CardId);

        switch (result)
        {
            case MatchingResult.Correct:
                front.IsSelected = false;
                back.IsSelected = false;
                front.IsMatched = true;
                back.IsMatched = true;
                _selectedFront = null;
                _selectedBack = null;
                FrontOptions = FrontOptions.Where(option => !option.IsMatched).ToArray();
                BackOptions = BackOptions.Where(option => !option.IsMatched).ToArray();
                StatusText = "Correct!";
                break;
            case MatchingResult.Wrong:
                front.IsSelected = false;
                back.IsSelected = false;
                _selectedFront = null;
                _selectedBack = null;
                StatusText = "Not a match! Time penalty.";
                break;
            case MatchingResult.Finished:
                StatusText = "Time's up!";
                break;
            case MatchingResult.AlreadyMatched:
                StatusText = "That pair is already matched.";
                break;
        }

        UpdateClock();
        if (_runner.IsFinished())
        {
            Finish();
        }
    }

    private void UpdateClock()
    {
        if (_runner is null)
        {
            return;
        }

        MatchedCount = _runner.MatchedCount;
        Mistakes = _runner.Mistakes;
        RemainingTimeText = FormatTime(_runner.RemainingTime);
    }

    private static string FormatTime(TimeSpan remaining) =>
        $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";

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
