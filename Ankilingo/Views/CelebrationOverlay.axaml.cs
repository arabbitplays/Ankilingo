using System;
using System.ComponentModel;
using Ankilingo.Animations;
using Ankilingo.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Labs.Lottie;
using Avalonia.Media;

namespace Ankilingo.Views;

public partial class CelebrationOverlay : UserControl
{
    private static readonly Uri BaseUri = new("avares://Ankilingo/");
    private CelebrationViewModel? _viewModel;

    public CelebrationOverlay()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as CelebrationViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdateAnimation();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CelebrationViewModel.IsVisible)
            or nameof(CelebrationViewModel.AnimationPath))
        {
            UpdateAnimation();
        }
    }

    private void UpdateAnimation()
    {
        AnimationHost.Children.Clear();

        if (_viewModel is null
            || !_viewModel.IsVisible
            || string.IsNullOrWhiteSpace(_viewModel.AnimationPath))
        {
            AnimationHost.IsVisible = false;
            return;
        }

        AnimationHost.IsVisible = true;

        if (string.Equals(
                _viewModel.AnimationPath,
                LottieAnimations.StreakFlame,
                StringComparison.Ordinal))
        {
            AnimationHost.Children.Add(new FlameAnimationControl
            {
                Width = 240,
                Height = 240,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            });
            return;
        }

        var animation = new Lottie(BaseUri)
        {
            Path = _viewModel.AnimationPath,
            AutoPlay = true,
            RepeatCount = 1,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Width = 240,
            Height = 240,
        };

        AnimationHost.Children.Add(animation);
    }
}
