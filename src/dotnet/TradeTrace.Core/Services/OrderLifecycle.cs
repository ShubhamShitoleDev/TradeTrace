using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed class OrderLifecycle
{
    private readonly OrderStateMachine _stateMachine = new();

    private readonly List<OrderEvent> _events = [];

    private readonly List<OrderEventSnapshot> _eventSnapshots = [];

    private readonly HashSet<string> _processedEventIds = new(StringComparer.Ordinal);

    public Order CurrentOrder { get; private set; }

    public IReadOnlyList<OrderEvent> Events => _events.AsReadOnly();

    public IReadOnlyList<OrderEventSnapshot> EventSnapshots => _eventSnapshots.AsReadOnly();

    public OrderLifecycle(Order initialOrder)
    {
        ArgumentNullException.ThrowIfNull(initialOrder);

        CurrentOrder = initialOrder;
    }

    public OrderLifecycle CreateSnapshot()
    {
        var snapshot = new OrderLifecycle(CurrentOrder);

        snapshot._events.AddRange(_events);
        snapshot._eventSnapshots.AddRange(_eventSnapshots);
        snapshot._processedEventIds.UnionWith(_processedEventIds);

        return snapshot;
    }

    public static OrderReplayResult Replay(Order initialOrder, IEnumerable<OrderEvent> events)
    {
        ArgumentNullException.ThrowIfNull(initialOrder);
        ArgumentNullException.ThrowIfNull(events);

        var lifecycle = new OrderLifecycle(initialOrder);
        var processedCount = 0;

        foreach (var orderEvent in events)
        {
            var result = lifecycle.Apply(orderEvent);

            if (!result.Success)
            {
                return new OrderReplayResult(false, null, processedCount, result.Error);
            }

            processedCount++;
        }

        return new OrderReplayResult(true, lifecycle.CurrentOrder, processedCount, null);
    }

    public OrderTransitionResult Apply(OrderEvent orderEvent)
    {
        ArgumentNullException.ThrowIfNull(orderEvent);

        if (_processedEventIds.Contains(orderEvent.EventId))
        {
            return OrderTransitionResult.Fail($"Duplicate event detected: {orderEvent.EventId}");
        }

        var result = _stateMachine.Apply(CurrentOrder, orderEvent);

        if (!result.Success || result.UpdatedOrder is null)
        {
            return result;
        }

        CurrentOrder = result.UpdatedOrder;

        SaveAcceptedEvent(orderEvent);

        return OrderTransitionResult.Ok(CurrentOrder);
    }

    public OrderTransitionResult ApplyExecutionReconciliation(OrderEvent orderEvent)
    {
        ArgumentNullException.ThrowIfNull(orderEvent);

        if (_processedEventIds.Contains(orderEvent.EventId))
        {
            return OrderTransitionResult.Fail($"Duplicate event detected: {orderEvent.EventId}");
        }

        var result = _stateMachine.ApplyExecutionReconciliation(CurrentOrder, orderEvent);

        if (!result.Success || result.UpdatedOrder is null)
        {
            return result;
        }

        CurrentOrder = result.UpdatedOrder;

        SaveAcceptedEvent(orderEvent);

        return OrderTransitionResult.Ok(CurrentOrder);
    }

    private void SaveAcceptedEvent(OrderEvent orderEvent)
    {
        _events.Add(orderEvent);

        _processedEventIds.Add(orderEvent.EventId);

        _eventSnapshots.Add(new OrderEventSnapshot(orderEvent, CurrentOrder));
    }
}
