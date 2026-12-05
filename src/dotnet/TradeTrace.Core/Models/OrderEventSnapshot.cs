
namespace TradeTrace.Core.Models;

/// <summary>
/// Captures an accepted order event together with the order state
/// immediately after that event was applied.
/// </summary>
public sealed record OrderEventSnapshot(
    OrderEvent Event,
    Order ResultingOrder
);

