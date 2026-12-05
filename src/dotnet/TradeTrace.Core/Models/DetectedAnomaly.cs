namespace TradeTrace.Core.Models;

public sealed record DetectedAnomaly(
    string AnomalyId,
    string OrderId,
    AnomalyType Type,
    string Severity,
    string Description,
    DateTimeOffset DetectedAt,
    string? Evidence
);
