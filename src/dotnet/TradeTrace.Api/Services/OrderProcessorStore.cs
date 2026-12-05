using System.Collections.Concurrent;
using TradeTrace.Core.Models;
using TradeTrace.Core.Services;

namespace TradeTrace.Api.Services;

public sealed class OrderProcessorStore
{
    private readonly ConcurrentDictionary<string, ExecutionReconciliationProcessor> _processors =
        new();

    public bool TryCreate(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var processor = new ExecutionReconciliationProcessor(order);

        return _processors.TryAdd(order.OrderId, processor);
    }

    public bool TryGet(string orderId, out ExecutionReconciliationProcessor? processor)
    {
        return _processors.TryGetValue(orderId, out processor);
    }
}
