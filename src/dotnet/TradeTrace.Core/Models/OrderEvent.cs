
namespace TradeTrace.Core.Models;

public sealed record OrderEvent(
    string EventId,
    string OrderId,
    OrderStatus Status,
    DateTimeOffset OccurredAt,
    decimal CumulativeFilledQuantity,
    decimal? AverageFillPrice,
    string? Reason,
    ExecutionType? ExecutionType = null,
    string? ExecutionReferenceId = null,
    decimal? LastQuantity = null,
    decimal? LastPrice = null
);
