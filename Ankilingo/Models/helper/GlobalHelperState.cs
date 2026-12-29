using System;
using System.Collections.Generic;
using Ankilingo.Models.helper;

namespace Ankilingo.Services.Helper;

public class GlobalHelperState
{
    private readonly LinkedList<Models.helper.Helper> _queue = new();

    public Models.helper.Helper? Current => _queue.First?.Value;

    public event Action<Models.helper.Helper?>? CurrentChanged;

    public bool Contains(Models.helper.Helper helper) => _queue.Contains(helper);

    public void Enqueue(Models.helper.Helper helper)
    {
        var wasEmpty = _queue.Count == 0;
        _queue.AddLast(helper);
        if (wasEmpty)
            Activate(helper);
    }

    public void EnqueueNext(Models.helper.Helper helper)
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

    private void Activate(Models.helper.Helper helper)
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
