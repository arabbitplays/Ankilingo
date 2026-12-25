using System;
using System.Collections.Generic;
using Ankilingo.Models.session;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public sealed record AnswerOption(string Label, IRelayCommand Command);

public partial class StandardGameViewModel : ViewModelBase
{
    private readonly SessionRunner? _runner;
    private readonly Action? _onFinished;
    private Card? _currentCard;

    public StandardGameViewModel()
    {
        AnswerOptions = Array.Empty<AnswerOption>();
        StatusText = "No card available.";
    }

    public StandardGameViewModel(SessionRunner runner, Action onFinished)
    {
        _runner = runner;
        _onFinished = onFinished;
        AnswerOptions =
        [
            new AnswerOption("Again", new RelayCommand(() => Answer(ProgressUpdate.RESET))),
            new AnswerOption("Keep", new RelayCommand(() => Answer(ProgressUpdate.KEEP))),
            new AnswerOption("Good", new RelayCommand(() => Answer(ProgressUpdate.INCREASE))),
            new AnswerOption("Easy", new RelayCommand(() => Answer(ProgressUpdate.STRONG_INCREASE))),
        ];
        LoadNextCard();
    }

    public IReadOnlyList<AnswerOption> AnswerOptions { get; private set; }

    [ObservableProperty]
    public partial string Frontside { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Backside { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsAnswerVisible { get; private set; }

    [ObservableProperty]
    public partial int CorrectlyAnswered { get; private set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    [RelayCommand]
    private void ShowAnswer() => IsAnswerVisible = true;

    [RelayCommand]
    private void Answer(ProgressUpdate update)
    {
        if (_runner is null || _currentCard is null || !IsAnswerVisible)
        {
            return;
        }

        _runner.AnswerCard(_currentCard, update);
        CorrectlyAnswered = _runner.CorrectlyAnswered;

        if (_runner.IsFinished())
        {
            Finish();
            return;
        }

        LoadNextCard();
    }

    [RelayCommand]
    private void GoBack() => Finish();

    private void LoadNextCard()
    {
        try
        {
            _currentCard = _runner!.PickNewCard();
        }
        catch (InvalidOperationException)
        {
            Finish();
            return;
        }

        Frontside = _currentCard.Frontside;
        Backside = _currentCard.Backside;
        IsAnswerVisible = false;
        StatusText = $"Correctly answered: {CorrectlyAnswered}";
    }

    private void Finish() => _onFinished?.Invoke();
}
