using System.ComponentModel;
using Ankilingo.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace Ankilingo.Views;

public partial class LearningView : UserControl
{
    private LearningViewModel? _viewModel;

    public LearningView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, System.EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as LearningViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnFinishedStandardButtonPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is LearningViewModel viewModel)
        {
            viewModel.ShowSessionFinishedMessageCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LearningViewModel.IsUnlockPopupOpen)
            && _viewModel?.IsUnlockPopupOpen == true)
        {
            ShowLockAnimation();
        }
    }

    private void ShowLockAnimation()
    {
        LockAnimationHost.Children.Clear();
        LockAnimationHost.Children.Add(new LockAnimationControl
        {
            Width = 144,
            Height = 144,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
    }
}
