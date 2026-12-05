using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed class AnomalyDetectionService
{
    private readonly AnomalyDetectionOptions _options;

    public AnomalyDetectionService(AnomalyDetectionOptions? options = null)
    {
        _options = options ?? new AnomalyDetectionOptions();

        if (_options.AcknowledgementTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Acknowledgement timeout must be positive."
            );

        if (_options.CancellationTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Cancellation timeout must be positive."
            );
    }

    public IReadOnlyList<DetectedAnomaly> Detect(Order order, DateTimeOffset detectedAt)
    {
        ArgumentNullException.ThrowIfNull(order);

        var anomalies = new List<DetectedAnomaly>();

        if (order.Status == OrderStatus.Rejected)
        {
            anomalies.Add(
                CreateAnomaly(
                    order,
                    AnomalyType.OrderRejected,
                    "High",
                    "Order was rejected.",
                    detectedAt,
                    null
                )
            );
        }

        if (
            order.Status == OrderStatus.PendingNew
            && detectedAt - order.UpdatedAt >= _options.AcknowledgementTimeout
        )
        {
            anomalies.Add(
                CreateAnomaly(
                    order,
                    AnomalyType.MissingAcknowledgement,
                    "High",
                    "Order is still pending acknowledgement beyond the configured timeout.",
                    detectedAt,
                    $"Pending duration: {detectedAt - order.UpdatedAt}"
                )
            );
        }

        if (
            order.Status == OrderStatus.PendingCancel
            && detectedAt - order.UpdatedAt >= _options.CancellationTimeout
        )
        {
            anomalies.Add(
                CreateAnomaly(
                    order,
                    AnomalyType.OrderStuckInPending,
                    "Medium",
                    "Order cancellation is pending beyond the configured timeout.",
                    detectedAt,
                    $"Pending duration: {detectedAt - order.UpdatedAt}"
                )
            );
        }

        return anomalies;
    }

    private static DetectedAnomaly CreateAnomaly(
        Order order,
        AnomalyType type,
        string severity,
        string description,
        DateTimeOffset detectedAt,
        string? evidence
    )
    {
        return new DetectedAnomaly(
            Guid.NewGuid().ToString("N"),
            order.OrderId,
            type,
            severity,
            description,
            detectedAt,
            evidence
        );
    }
}
