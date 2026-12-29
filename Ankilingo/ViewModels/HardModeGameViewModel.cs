using System;
using Ankilingo.Models.hard;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class HardModeGameViewModel : ViewModelBase
{
    private readonly HardModeRunner? _runner;
    private readonly Action? _onFinished;
    private HardModePrompt? _currentPrompt;
    private bool _finished;

    public HardModeGameViewModel()
    {
        StatusText = "No card available.";
    }

    public HardModeGameViewModel(HardModeRunner runner, Action onFinished)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
        LoadNextCard();
    }

    [ObservableProperty]
    private string _frontside = string.Empty;

    [ObservableProperty]
    private string _backside = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotes))]
    private string _notes = string.Empty;

    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    [ObservableProperty]
    private string _jobDescription = string.Empty;

    [ObservableProperty]
    private bool _isAnswerVisible;

    [ObservableProperty]
    private double _progressPercent;

    [ObservableProperty]
    private string _progressText = "0%";

    [ObservableProperty]
    private int _completedCards;

    [ObservableProperty]
    private int _totalCards;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [RelayCommand]
    private void ShowAnswer() => IsAnswerVisible = true;

    [RelayCommand]
    private void AnswerCorrect() => Answer(HardModeAnswer.Correct);

    [RelayCommand]
    private void AnswerFalse() => Answer(HardModeAnswer.False);

    [RelayCommand]
    private void GoBack() => Finish();

    public void Answer(HardModeAnswer answer)
    {
        if (_runner is null || _currentPrompt is null || !IsAnswerVisible || _finished)
        {
            return;
        }

        _runner.AnswerCard(_currentPrompt, answer);
        UpdateProgress();

        if (_runner.IsFinished())
        {
            Finish();
            return;
        }

        LoadNextCard();
    }

    private void LoadNextCard()
    {
        if (_runner is null)
        {
            return;
        }

        try
        {
            _currentPrompt = _runner.PickNewCard();
        }
        catch (InvalidOperationException)
        {
            Finish();
            return;
        }

        Frontside = _currentPrompt.Card.Frontside;
        Backside = _currentPrompt.Card.Backside;
        Notes = _currentPrompt.Card.Notes;
        JobDescription = _currentPrompt.JobDescription;
        IsAnswerVisible = false;
        UpdateProgress();
    }

    private void UpdateProgress()
    {
        TotalCards = _runner?.TotalCards ?? 0;
        CompletedCards = _runner?.CompletedCards ?? 0;
        ProgressPercent = TotalCards > 0 ? CompletedCards * 100.0 / TotalCards : 0;
        ProgressText = $"{Math.Round(ProgressPercent, MidpointRounding.AwayFromZero):0}%";
    }

    private void Finish()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        _onFinished?.Invoke();
    }
}
