using System;
using System.Collections.Generic;

namespace Ankilingo.Models.Helpers;

public class GlobalHelperState
{
    private readonly LinkedList<Helper> _queue = new();

    public Helper? Current => _queue.First?.Value;

    public event Action<Helper?>? CurrentChanged;

    public bool Contains(Helper helper) => _queue.Contains(helper);

    public void Enqueue(Helper helper)
    {
        var wasEmpty = _queue.Count == 0;
        _queue.AddLast(helper);
        if (wasEmpty)
            Activate(helper);
    }

    public void EnqueueNext(Helper helper)
    {
        if (_queue.Count == 0)
        {
            Enqueue(helper);
            return;
        }

        _queue.AddAfter(_queue.First!, helper);
    }

    public void Clear()
    {
        if (_queue.Count == 0)
            return;

        _queue.First!.Value.Closed -= OnCurrentClosed;
        _queue.Clear();
        CurrentChanged?.Invoke(null);
    }

    private void Activate(Helper helper)
    {
        helper.Closed += OnCurrentClosed;
        helper.Reset();
        CurrentChanged?.Invoke(helper);
    }

    private void OnCurrentClosed()
    {
        var closed = _queue.First!.Value;
        _queue.RemoveFirst();
        closed.Closed -= OnCurrentClosed;

        if (_queue.First is { } next)
            Activate(next.Value);
        else
            CurrentChanged?.Invoke(null);
    }
}
