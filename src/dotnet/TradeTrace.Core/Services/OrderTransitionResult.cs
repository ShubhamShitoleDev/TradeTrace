
using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed record OrderTransitionResult(
    bool Success,
    Order? UpdatedOrder,
    string? Error)
{
    public static OrderTransitionResult Ok(Order order)
        => new(true, order, null);

    public static OrderTransitionResult Fail(string error)
        => new(false, null, error);
}
