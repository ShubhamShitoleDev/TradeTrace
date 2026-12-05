namespace TradeTrace.Core.Models;

public sealed record OrderInvestigationReport(
    string OrderId,
    OrderStatus CurrentStatus,
    decimal OrderedQuantity,
    decimal FilledQuantity,
    decimal? AverageFillPrice,
    IReadOnlyList<InvestigationTimelineEvent> Timeline,
    IReadOnlyList<string> Findings,
    IReadOnlyList<DetectedAnomaly> Anomalies
);
