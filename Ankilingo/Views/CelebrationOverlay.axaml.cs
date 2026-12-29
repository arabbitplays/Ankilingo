using System;
using System.ComponentModel;
using Ankilingo.ViewModels;
using Avalonia;
using Avalonia.Controls;

namespace Ankilingo.Views;

public partial class CelebrationOverlay : UserControl
{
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
            or nameof(CelebrationViewModel.UseFlameAnimation))
        {
            UpdateAnimation();
        }
    }

    private void UpdateAnimation()
    {
        AnimationHost.Children.Clear();

        if (_viewModel is null || !_viewModel.IsVisible)
        {
            AnimationHost.IsVisible = false;
            return;
        }

        AnimationHost.IsVisible = true;

        if (_viewModel.UseFlameAnimation)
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

        var animation = new CelebrationAnimationControl
        {
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Width = 240,
            Height = 240,
        };

        AnimationHost.Children.Add(animation);
    }
}
