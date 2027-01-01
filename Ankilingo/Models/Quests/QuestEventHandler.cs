using System;
using System.Collections.Generic;
using Ankilingo.Models.Events;

namespace Ankilingo.Models.Quests;

/// <summary>
///     Subscribes to the event message queue and forwards every message to the current
///     quest instances. Progress changes are forwarded to the supplied persistence callback.
/// </summary>
public sealed class QuestEventHandler
{
    private readonly Func<IReadOnlyList<QuestInstance>> _getCurrentInstances;
    private readonly Action _onProgressChanged;

    public QuestEventHandler(
        EventMessageQueue eventMessageQueue,
        Func<IReadOnlyList<QuestInstance>> getCurrentInstances,
        Action? onProgressChanged = null)
    {
        ArgumentNullException.ThrowIfNull(eventMessageQueue);
        _getCurrentInstances = getCurrentInstances
            ?? throw new ArgumentNullException(nameof(getCurrentInstances));
        _onProgressChanged = onProgressChanged ?? (() => { });
        eventMessageQueue.Subscribe(HandleEvent);
    }

    public void HandleEvent(EventMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        bool changed = false;
        foreach (QuestInstance instance in _getCurrentInstances())
        {
            int progressBefore = instance.Progress;
            instance.HandleEvent(message);
            if (instance.Progress != progressBefore)
            {
                changed = true;
            }
        }

        if (changed)
        {
            _onProgressChanged();
        }
    }
}
