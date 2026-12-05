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

        // Build timeline using historical order snapshots.
        var timeline = lifecycle
            .EventSnapshots.OrderBy(snapshot => snapshot.Event.OccurredAt)
            .Select(snapshot =>
            {
                var orderEvent = snapshot.Event;
                var resultingOrder = snapshot.ResultingOrder;

                return new InvestigationTimelineEvent(
                    orderEvent.EventId,
                    orderEvent.OrderId,
                    resultingOrder.Status,
                    orderEvent.OccurredAt,
                    resultingOrder.FilledQuantity,
                    resultingOrder.AverageFillPrice,
                    orderEvent.Reason,
                    orderEvent.ExecutionType,
                    orderEvent.ExecutionReferenceId,
                    orderEvent.LastQuantity,
                    orderEvent.LastPrice
                );
            })
            .ToList();

        // Resolve order-level anomalies whose conditions are no longer active.
        ResolveStaleOrderAnomalies(order);

        // Detect and register anomalies for the current order state.
        var detectedAnomalies = _anomalyDetectionService.Detect(order, investigationTime);

        _anomalyRegistry.Register(detectedAnomalies);

        var activeAnomalies = _anomalyRegistry
            .GetActive()
            .Where(anomaly => anomaly.OrderId == order.OrderId)
            .ToList();

        var findings = timeline
            .Where(eventItem => eventItem.Status == OrderStatus.Rejected)
            .Select(eventItem =>
                $"Order rejected at {eventItem.OccurredAt:O}. Reason: "
                + (eventItem.Reason ?? "No rejection reason provided.")
            )
            .ToList();

        findings.AddRange(activeAnomalies.Select(anomaly => anomaly.Description));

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

    private void ResolveStaleOrderAnomalies(Order order)
    {
        if (order.Status != OrderStatus.Rejected)
        {
            _anomalyRegistry.Resolve(order.OrderId, AnomalyType.OrderRejected);
        }

        if (order.Status != OrderStatus.PendingNew)
        {
            _anomalyRegistry.Resolve(order.OrderId, AnomalyType.MissingAcknowledgement);
        }

        if (order.Status != OrderStatus.PendingCancel)
        {
            _anomalyRegistry.Resolve(order.OrderId, AnomalyType.OrderStuckInPending);
        }
    }
}
