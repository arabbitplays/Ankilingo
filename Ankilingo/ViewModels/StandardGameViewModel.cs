using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Models.session;
using Ankilingo.Services.Helper;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public sealed record AnswerOption(string Label, TimeSpan Interval, IRelayCommand Command)
{
    public string IntervalText => IntervalHelper.Format(Interval);
}

public partial class StandardGameViewModel : ViewModelBase
{
    private const string HalfwayHelperId = "lesson_halfway";
    private readonly StandardModeRunner? _runner;
    private readonly Action? _onFinished;
    private readonly bool _debugMode;
    private readonly HelperService? _helperService;
    private readonly Action<Card>? _editNote;
    private readonly Action<Card>? _deleteNote;
    private bool _halfwayHelperShown;
    private bool _finished;

    public StandardGameViewModel()
    {
        AnswerOptions = Array.Empty<AnswerOption>();
        StatusText = "No card available.";
    }

    public StandardGameViewModel(
        StandardModeRunner runner,
        Action onFinished,
        ProgramOptions? options = null,
        HelperService? helperService = null,
        Action<Card>? editNote = null,
        Action<Card>? deleteNote = null)
    {
        _runner = runner;
        _onFinished = onFinished;
        _debugMode = options?.Debug ?? false;
        _helperService = helperService;
        _editNote = editNote;
        _deleteNote = deleteNote;
        LoadNextCard();
    }

    public bool ShowQueueStatus => _debugMode;

    [ObservableProperty]
    public partial IReadOnlyList<AnswerOption> AnswerOptions { get; private set; }

    public event Action? CardsAnswered;

    [ObservableProperty]
    public partial string Frontside { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Backside { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotes))]
    public partial string Notes { get; private set; } = string.Empty;

    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    [ObservableProperty]
    public partial bool IsAnswerVisible { get; private set; }

    [ObservableProperty]
    public partial int ReviewCount { get; private set; }

    [ObservableProperty]
    public partial int UntouchedCount { get; private set; }

    [ObservableProperty]
    public partial int LearningCount { get; private set; }

    [ObservableProperty]
    public partial double ProgressPercent { get; private set; }

    [ObservableProperty]
    public partial string ProgressText { get; private set; } = "0%";

    [ObservableProperty]
    public partial int CompletedCards { get; private set; }

    [ObservableProperty]
    public partial int TotalCards { get; private set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    [RelayCommand]
    private void ShowAnswer() => IsAnswerVisible = true;

    [RelayCommand]
    private void EditNote()
    {
        if (_runner?.CurrentCard is { } card)
            _editNote?.Invoke(card);
    }

    [RelayCommand]
    private void DeleteNote()
    {
        if (_runner?.CurrentCard is { } card)
            _deleteNote?.Invoke(card);
    }

    [RelayCommand]
    public void Answer(ProgressUpdate update)
    {
        if (_runner?.CurrentCard is not { } currentCard || !IsAnswerVisible)
        {
            return;
        }

        _runner.AnswerCard(currentCard, update);
        UpdateProgress();
        UpdateQueueStatus();

        if (_runner.IsFinished())
        {
            Finish();
            return;
        }

        TryShowHalfwayHelper();
        CardsAnswered?.Invoke();
        LoadNextCard();
    }

    private void TryShowHalfwayHelper()
    {
        if (_halfwayHelperShown || _helperService is null || _runner is null)
        {
            return;
        }

        if (ProgressPercent < 50)
        {
            return;
        }

        _halfwayHelperShown = true;
        _helperService.Show(HalfwayHelperId);
    }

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
            UpdateQueueStatus();
            if (isActive)
                Finish();
            return;
        }

        if (_runner.CurrentCard is not { } current)
        {
            LoadNextCard(isActive);
            return;
        }

        Frontside = current.Frontside;
        Backside = current.Backside;
        Notes = current.Notes;
        UpdateAnswerOptions();
        UpdateProgress();
        UpdateQueueStatus();
    }

    private void LoadNextCard(bool isActive = true)
    {
        if (_runner is null)
            return;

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

        Card current = _runner.CurrentCard!;
        Frontside = current.Frontside;
        Backside = current.Backside;
        Notes = current.Notes;
        IsAnswerVisible = false;
        UpdateAnswerOptions();
        UpdateProgress();
        UpdateQueueStatus();
    }

    private void UpdateProgress()
    {
        TotalCards = _runner?.TotalCards ?? 0;
        CompletedCards = _runner?.CompletedCards ?? 0;
        ProgressPercent = TotalCards > 0 ? CompletedCards * 100.0 / TotalCards : 0;
        ProgressText = $"{Math.Round(ProgressPercent, MidpointRounding.AwayFromZero):0}%";
    }

    private void UpdateAnswerOptions()
    {
        if (_runner?.CurrentCard is not { } currentCard)
            return;
        Dictionary<ProgressUpdate, TimeSpan> intervals = _runner.GetTimeSpanOptions(currentCard);
        AnswerOptions =
        [
            new AnswerOption("Reset", intervals[ProgressUpdate.RESET], new RelayCommand(() => Answer(ProgressUpdate.RESET))),
            new AnswerOption("Hard", intervals[ProgressUpdate.KEEP], new RelayCommand(() => Answer(ProgressUpdate.KEEP))),
            new AnswerOption("Good", intervals[ProgressUpdate.INCREASE], new RelayCommand(() => Answer(ProgressUpdate.INCREASE))),
            new AnswerOption("Easy", intervals[ProgressUpdate.STRONG_INCREASE], new RelayCommand(() => Answer(ProgressUpdate.STRONG_INCREASE))),
        ];
    }

    private void UpdateQueueStatus()
    {
        ReviewCount = _runner!.ReviewCount;
        UntouchedCount = _runner.UntouchedCount;
        LearningCount = _runner.LearningCount;
        StatusText = _debugMode
            ? $"Review: {ReviewCount} | Untouched: {UntouchedCount} | Learning: {LearningCount}"
            : string.Empty;
    }

    private void Finish()
    {
        if (_finished)
            return;

        _finished = true;
        _onFinished?.Invoke();
    }
}
