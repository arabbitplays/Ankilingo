using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Ankilingo.ViewModels;

/// <summary>
///     The main window's page history. Views that hold a running study session register a
///     release action, which runs once the view leaves the history for good.
/// </summary>
public sealed partial class NavigationStack : ObservableObject
{
    private readonly Stack<ViewModelBase> _backStack = new();
    private readonly Dictionary<ViewModelBase, Action> _sessionReleases = new();

    public NavigationStack(ViewModelBase root)
    {
        Current = root ?? throw new ArgumentNullException(nameof(root));
    }

    [ObservableProperty]
    public partial ViewModelBase Current { get; private set; }

    /// <summary>Views below <see cref="Current" />, most recent first, without duplicates.</summary>
    public IEnumerable<ViewModelBase> BackStack => _backStack.Distinct();

    /// <summary>Raised after going back, with the view that is current again.</summary>
    public event Action<ViewModelBase>? ReturnedTo;

    public void Push(ViewModelBase view)
    {
        if (ReferenceEquals(Current, view))
            return;

        _backStack.Push(Current);
        Current = view;
    }

    /// <summary>Shows <paramref name="view" /> instead of the current view, keeping the history below.</summary>
    public void Replace(ViewModelBase view) => Current = view;

    /// <summary>Clears the history and shows <paramref name="root" />, releasing every session in it.</summary>
    public void ResetTo(ViewModelBase root)
    {
        foreach (ViewModelBase view in _backStack.Append(Current).Distinct().ToArray())
            Release(view);
        _backStack.Clear();
        Current = root;
    }

    public bool Back()
    {
        if (!_backStack.TryPop(out ViewModelBase? previous))
            return false;

        ViewModelBase leaving = Current;
        Current = previous;
        Release(leaving);
        ReturnedTo?.Invoke(Current);
        return true;
    }

    /// <summary>
    ///     Leaves the current view for <paramref name="view" />, which replaces the previous entry.
    ///     Used when the previous view was rebuilt, such as a reloaded deck.
    /// </summary>
    public void BackTo(ViewModelBase view)
    {
        if (_backStack.TryPop(out ViewModelBase? popped) && !ReferenceEquals(popped, view))
            Release(popped);

        ViewModelBase leaving = Current;
        Current = view;
        if (!ReferenceEquals(leaving, view))
            Release(leaving);

        ReturnedTo?.Invoke(Current);
    }

    public void ReleaseWhenClosed(ViewModelBase view, Action release) => _sessionReleases[view] = release;

    public void Release(ViewModelBase view)
    {
        if (_sessionReleases.Remove(view, out Action? release))
            release();
    }
}
