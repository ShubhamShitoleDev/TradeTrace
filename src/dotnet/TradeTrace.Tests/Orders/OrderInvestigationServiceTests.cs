using TradeTrace.Core.Models;
using TradeTrace.Core.Services;
using Xunit;

namespace TradeTrace.Tests.Orders;

public class OrderInvestigationServiceTests
{
    private static OrderLifecycle CreateLifecycle(
        string orderId,
        OrderStatus status,
        DateTimeOffset now
    )
    {
        var order = new Order(
            orderId,
            $"CLIENT-{orderId}",
            "INFY",
            OrderSide.Buy,
            100,
            status,
            0,
            null,
            now.AddMinutes(-1),
            now
        );

        return new OrderLifecycle(order);
    }

    [Fact]
    public void CreateReport_RejectedOrder_ShouldReturnFindingAndAnomaly()
    {
        var now = DateTimeOffset.UtcNow;

        var lifecycle = CreateLifecycle("ORDER-REJECTED", OrderStatus.Rejected, now);

        var detection = new AnomalyDetectionService();
        var registry = new AnomalyRegistry();
        var service = new OrderInvestigationService(detection, registry);

        var report = service.CreateReport(lifecycle, now);

        Assert.Contains(report.Findings, f => f.Contains("rejected"));
        Assert.Contains(report.Anomalies, a =>
            a.Type == AnomalyType.OrderRejected && a.Severity == "High"
        );
    }

    [Fact]
    public void CreateReport_PendingNewBeyondTimeout_ShouldReturnMissingAcknowledgement()
    {
        var now = DateTimeOffset.UtcNow;

        var lifecycle = CreateLifecycle(
            "ORDER-PENDING",
            OrderStatus.PendingNew,
            now.AddSeconds(-15)
        );

        var service = new OrderInvestigationService(
            new AnomalyDetectionService(),
            new AnomalyRegistry()
        );

        var report = service.CreateReport(lifecycle, now);

        Assert.Contains(report.Anomalies, a => a.Type == AnomalyType.MissingAcknowledgement);
    }

    [Fact]
    public void CreateReport_RepeatedRequest_ShouldNotRegisterDuplicateAnomaly()
    {
        var now = DateTimeOffset.UtcNow;

        var lifecycle = CreateLifecycle("ORDER-DUPLICATE", OrderStatus.Rejected, now);

        var registry = new AnomalyRegistry();

        var service = new OrderInvestigationService(new AnomalyDetectionService(), registry);

        var firstReport = service.CreateReport(lifecycle, now);
        var secondReport = service.CreateReport(lifecycle, now.AddSeconds(1));

        Assert.Single(firstReport.Anomalies);
        Assert.Single(secondReport.Anomalies);
        Assert.Single(registry.GetActive());
    }

    [Fact]
    public void CreateReport_DifferentOrders_ShouldKeepAnomaliesIsolated()
    {
        var now = DateTimeOffset.UtcNow;

        var firstLifecycle = CreateLifecycle("ORDER-001", OrderStatus.Rejected, now);

        var secondLifecycle = CreateLifecycle("ORDER-002", OrderStatus.Rejected, now);

        var registry = new AnomalyRegistry();

        var service = new OrderInvestigationService(new AnomalyDetectionService(), registry);

        var firstReport = service.CreateReport(firstLifecycle, now);
        var secondReport = service.CreateReport(secondLifecycle, now);

        Assert.All(firstReport.Anomalies, a => Assert.Equal("ORDER-001", a.OrderId));

        Assert.All(secondReport.Anomalies, a => Assert.Equal("ORDER-002", a.OrderId));

        Assert.Equal(2, registry.GetActive().Count);
    }

    [Fact]
    public void CreateReport_AcknowledgementReceived_ShouldResolveMissingAcknowledgement()
    {
        var now = DateTimeOffset.UtcNow;

        var order = new Order(
            "ORDER-ACK",
            "CLIENT-ACK",
            "INFY",
            OrderSide.Buy,
            100,
            OrderStatus.PendingNew,
            0,
            null,
            now.AddMinutes(-1),
            now.AddSeconds(-15)
        );

        var lifecycle = new OrderLifecycle(order);
        var registry = new AnomalyRegistry();

        var service = new OrderInvestigationService(new AnomalyDetectionService(), registry);

        var firstReport = service.CreateReport(lifecycle, now);

        Assert.Contains(firstReport.Anomalies, a => a.Type == AnomalyType.MissingAcknowledgement);

        var acknowledgement = new OrderEvent(
            "ACK-EVENT-001",
            "ORDER-ACK",
            OrderStatus.New,
            now.AddSeconds(1),
            0,
            null,
            null
        );

        var result = lifecycle.Apply(acknowledgement);

        Assert.True(result.Success);

        var secondReport = service.CreateReport(lifecycle, now.AddSeconds(2));

        Assert.DoesNotContain(secondReport.Anomalies, a =>
            a.Type == AnomalyType.MissingAcknowledgement
        );
    }

    [Fact]
    public void CreateReport_CancelAcknowledged_ShouldResolveStuckCancellation()
    {
        var now = DateTimeOffset.UtcNow;

        var order = new Order(
            "ORDER-CANCEL",
            "CLIENT-CANCEL",
            "INFY",
            OrderSide.Buy,
            100,
            OrderStatus.PendingCancel,
            0,
            null,
            now.AddMinutes(-1),
            now.AddSeconds(-20)
        );

        var lifecycle = new OrderLifecycle(order);
        var registry = new AnomalyRegistry();

        var service = new OrderInvestigationService(new AnomalyDetectionService(), registry);

        var firstReport = service.CreateReport(lifecycle, now);

        Assert.Contains(firstReport.Anomalies, a => a.Type == AnomalyType.OrderStuckInPending);

        var cancellation = new OrderEvent(
            "CANCEL-EVENT-001",
            "ORDER-CANCEL",
            OrderStatus.Canceled,
            now.AddSeconds(1),
            0,
            null,
            null
        );

        var result = lifecycle.Apply(cancellation);

        Assert.True(result.Success);

        var secondReport = service.CreateReport(lifecycle, now.AddSeconds(2));

        Assert.DoesNotContain(secondReport.Anomalies, a =>
            a.Type == AnomalyType.OrderStuckInPending
        );
    }
}
