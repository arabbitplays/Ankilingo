using System;
using System.Collections.Generic;
using System.Linq;

namespace Ankilingo.Models.events;

/// <summary>
///     In-process event message queue. Consumers subscribe once at startup with a handler
///     and an optional list of <see cref="EventMessage" /> types they are interested in.
///     When the list is empty, the consumer receives every message.
/// </summary>
public sealed class EventMessageQueue
{
    private readonly object _gate = new();
    private readonly List<Subscription> _subscriptions = [];

    public void Subscribe(Action<EventMessage> handler, params Type[] eventTypes)
    {
        ArgumentNullException.ThrowIfNull(handler);
        eventTypes ??= [];

        foreach (Type eventType in eventTypes)
        {
            if (eventType is null)
                throw new ArgumentException("Event types cannot contain null entries.", nameof(eventTypes));

            if (!typeof(EventMessage).IsAssignableFrom(eventType))
                throw new ArgumentException(
                    $"Type '{eventType.FullName}' does not implement {nameof(EventMessage)}.",
                    nameof(eventTypes));
        }

        var subscription = new Subscription(handler, eventTypes.ToArray());
        lock (_gate)
        {
            _subscriptions.Add(subscription);
        }
    }

    /// <summary>Publishes a message to every matching subscriber.</summary>
    public void Publish(EventMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        Subscription[] snapshot;
        lock (_gate)
        {
            snapshot = _subscriptions.ToArray();
        }

        foreach (Subscription subscription in snapshot)
        {
            if (subscription.Accepts(message))
            {
                subscription.Handler(message);
            }
        }
    }

    /// <summary>Alias for <see cref="Publish" /> to enqueue a message for delivery.</summary>
    public void Enqueue(EventMessage message) => Publish(message);

    private sealed record Subscription(Action<EventMessage> Handler, Type[] EventTypes)
    {
        public bool Accepts(EventMessage message)
        {
            if (EventTypes.Length == 0)
            {
                return true;
            }

            Type messageType = message.GetType();
            return EventTypes.Any(type => type.IsAssignableFrom(messageType));
        }
    }
}
