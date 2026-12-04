using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed record OrderReplayResult(
    bool Success,
    Order? FinalOrder,
    int ProcessedEventCount,
    string? Error
);
