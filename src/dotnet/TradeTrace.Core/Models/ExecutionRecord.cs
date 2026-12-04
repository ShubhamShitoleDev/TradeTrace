
namespace TradeTrace.Core.Models;

public sealed record ExecutionRecord(
    string ExecutionId,
    string OrderId,
    decimal Quantity,
    decimal Price,
    DateTimeOffset OccurredAt,
    bool IsActive = true
);
