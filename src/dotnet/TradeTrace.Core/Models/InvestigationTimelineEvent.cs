namespace TradeTrace.Core.Models;

public sealed record InvestigationTimelineEvent(
    string EventId,
    string OrderId,
    OrderStatus Status,
    DateTimeOffset OccurredAt,
    decimal CumulativeFilledQuantity,
    decimal? AverageFillPrice,
    string? Reason,
    ExecutionType? ExecutionType,
    string? ExecutionReferenceId,
    decimal? LastQuantity,
    decimal? LastPrice
);
