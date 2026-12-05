using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed class OrderInvestigationService
{
    private readonly AnomalyDetectionService _anomalyDetectionService;
    private readonly AnomalyRegistry _anomalyRegistry;

    public OrderInvestigationService(
        AnomalyDetectionService anomalyDetectionService,
        AnomalyRegistry anomalyRegistry
    )
    {
        _anomalyDetectionService = anomalyDetectionService;
        _anomalyRegistry = anomalyRegistry;
    }

    public OrderInvestigationReport CreateReport(
        OrderLifecycle lifecycle,
        DateTimeOffset? detectedAt = null
    )
    {
        ArgumentNullException.ThrowIfNull(lifecycle);

        var order = lifecycle.CurrentOrder;
        var investigationTime = detectedAt ?? DateTimeOffset.UtcNow;

        var timeline = lifecycle
            .Events.OrderBy(e => e.OccurredAt)
            .Select(e => new InvestigationTimelineEvent(
                e.EventId,
                e.OrderId,
                e.Status != OrderStatus.Unknown ? e.Status
                    : e.CumulativeFilledQuantity >= order.Quantity ? OrderStatus.Filled
                    : e.CumulativeFilledQuantity > 0 ? OrderStatus.PartiallyFilled
                    : OrderStatus.New,
                e.OccurredAt,
                e.CumulativeFilledQuantity,
                e.AverageFillPrice,
                e.Reason,
                e.ExecutionType,
                e.ExecutionReferenceId,
                e.LastQuantity,
                e.LastPrice
            ))
            .ToList();

        var detectedAnomalies = _anomalyDetectionService.Detect(order, investigationTime);

        _anomalyRegistry.Register(detectedAnomalies);

        var activeAnomalies = _anomalyRegistry
            .GetActive()
            .Where(a => a.OrderId == order.OrderId)
            .ToList();

        var findings = timeline
            .Where(e => e.Status == OrderStatus.Rejected)
            .Select(e =>
                $"Order rejected at {e.OccurredAt:O}. Reason: "
                + (e.Reason ?? "No rejection reason provided.")
            )
            .ToList();

        findings.AddRange(activeAnomalies.Select(a => a.Description));

        return new OrderInvestigationReport(
            order.OrderId,
            order.Status,
            order.Quantity,
            order.FilledQuantity,
            order.AverageFillPrice,
            timeline,
            findings.Distinct().ToList(),
            activeAnomalies
        );
    }
}
