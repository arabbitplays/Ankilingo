using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;
using Ankilingo.Models.hard;
using Ankilingo.Models.helper;
using Ankilingo.Services.Helper;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class HardModeGameViewModel : ViewModelBase
{
    private readonly HardModeRunner? _runner;
    private readonly Action? _onFinished;
    private readonly Action<Card>? _editNote;
    private readonly Action<Card>? _deleteNote;
    private readonly HelperService? _helperService;
    private bool _finished;
    private bool _halfwayHelperShown;

    public HardModeGameViewModel()
    {
        StatusText = "No card available.";
    }

    public HardModeGameViewModel(
        HardModeRunner runner,
        Action onFinished,
        Action<Card>? editNote = null,
        Action<Card>? deleteNote = null,
        HelperService? helperService = null)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
        _editNote = editNote;
        _deleteNote = deleteNote;
        _helperService = helperService;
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
    private void EditNote()
    {
        if (_runner?.CurrentPrompt is { } prompt)
            _editNote?.Invoke(prompt.Card);
    }

    [RelayCommand]
    private void DeleteNote()
    {
        if (_runner?.CurrentPrompt is { } prompt)
            _deleteNote?.Invoke(prompt.Card);
    }

    [RelayCommand]
    private void AnswerCorrect() => Answer(HardModeAnswer.Correct);

    [RelayCommand]
    private void AnswerFalse() => Answer(HardModeAnswer.False);

    [RelayCommand]
    private void GoBack() => Finish();

    /// <summary>
    ///     Re-reads the current card from the runner after it has been synchronized.
    ///     This is the only hook a game view needs for background persistence changes.
    /// </summary>
    public void RefreshCurrentCard(bool isActive = true)
    {
        if (_runner is null)
            return;

        if (_runner.IsFinished())
        {
            UpdateProgress();
            if (isActive)
                Finish();
            return;
        }

        if (_runner.CurrentPrompt is not { } prompt)
        {
            LoadNextCard(isActive);
            return;
        }

        Frontside = prompt.Card.Frontside;
        Backside = prompt.Card.Backside;
        Notes = prompt.Card.Notes;
        JobDescription = prompt.JobDescription;
        UpdateProgress();
    }

    public void Answer(HardModeAnswer answer)
    {
        if (_runner?.CurrentPrompt is not { } prompt || !IsAnswerVisible || _finished)
        {
            return;
        }

        _runner.AnswerCard(prompt, answer);
        UpdateProgress();

        if (_runner.IsFinished())
        {
            Finish();
            return;
        }

        TryShowHalfwayHelper();
        LoadNextCard();
    }

    private void TryShowHalfwayHelper()
    {
        if (_halfwayHelperShown || _helperService is null)
        {
            return;
        }

        if (ProgressPercent < 50)
        {
            return;
        }

        _halfwayHelperShown = true;
        _helperService.Show(HelperIds.LessonHalfway);
    }

    private void LoadNextCard(bool isActive = true)
    {
        if (_runner is null)
        {
            return;
        }

        try
        {
            _runner.PickNewCard();
        }
        catch (InvalidOperationException)
        {
            if (isActive)
                Finish();
            return;
        }

        HardModePrompt prompt = _runner.CurrentPrompt!;
        Frontside = prompt.Card.Frontside;
        Backside = prompt.Card.Backside;
        Notes = prompt.Card.Notes;
        JobDescription = prompt.JobDescription;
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
