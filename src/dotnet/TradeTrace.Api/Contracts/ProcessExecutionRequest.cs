using TradeTrace.Core.Models;

namespace TradeTrace.Api.Contracts;

public sealed record ProcessExecutionRequest(
    string EventId,
    ExecutionType ExecutionType,
    string? ExecutionReferenceId,
    decimal? LastQuantity,
    decimal? LastPrice,
    decimal CumulativeFilledQuantity,
    decimal? AverageFillPrice,
    DateTimeOffset OccurredAt,
    string? Reason
);
