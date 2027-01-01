using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Ankilingo.Models.Helpers;

public class Helper
{
    public string Id { get; }
    public IReadOnlyList<HelperState> Roots { get; }
    public bool CanBeMuted { get; }
    public bool Muted { get; set; }
    public bool ShowOnce { get; }
    public bool HasBeenShown { get; set; }

    public HelperState CurrentState => _history.Peek();

    public event Action? StateChanged;
    public event Action? Closed;

    private readonly Action _muteSelf;
    private readonly Stack<HelperState> _history = new();

    public Helper(
        string id,
        bool canBeMuted,
        bool showOnce,
        Action muteSelf,
        Func<Helper, IEnumerable<HelperState>> buildRoots)
    {
        Id = id;
        CanBeMuted = canBeMuted;
        ShowOnce = showOnce;
        _muteSelf = muteSelf;
        Roots = buildRoots(this).ToList();
        Debug.Assert(Roots.Count > 0, $"Helper '{Id}' has no root states — every state was filtered out for the current build mode.");
    }

    public void Reset()
    {
        _history.Clear();
        _history.Push(Roots[Random.Shared.Next(Roots.Count)]);
        Muted = false;
        StateChanged?.Invoke();
    }

    public void Close()
    {
        if (Muted && CanBeMuted)
            _muteSelf();
        Closed?.Invoke();
    }

    public void NextState()
    {
        var children = _history.Peek().Children;
        if (children.Length == 0)
        {
            Close();
            return;
        }

        _history.Push(children[Random.Shared.Next(children.Length)]);
        StateChanged?.Invoke();
    }

    public void PrevState()
    {
        if (_history.Count <= 1)
            return;

        _history.Pop();
        StateChanged?.Invoke();
    }
}
