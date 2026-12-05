using TradeTrace.Core.Models;
using TradeTrace.Core.Services;
using Xunit;

namespace TradeTrace.Tests.Orders;

public class AnomalyDetectionServiceTests
{
    private static Order CreateOrder(OrderStatus status, DateTimeOffset updatedAt)
    {
        return new Order(
            orderId: "TEST-ORDER-001",
            clientOrderId: "CLIENT-001",
            symbol: "INFY",
            side: OrderSide.Buy,
            quantity: 100,
            status: status,
            filledQuantity: 0,
            averageFillPrice: null,
            createdAt: updatedAt.AddMinutes(-1),
            updatedAt: updatedAt
        );
    }

    [Fact]
    public void Detect_RejectedOrder_ShouldReturnRejectionAnomaly()
    {
        var now = DateTimeOffset.UtcNow;
        var order = CreateOrder(OrderStatus.Rejected, now);
        var service = new AnomalyDetectionService();

        var result = service.Detect(order, now);

        Assert.Single(result);
        Assert.Equal(AnomalyType.OrderRejected, result[0].Type);
        Assert.Equal("High", result[0].Severity);
    }

    [Fact]
    public void Detect_PendingNewBeyondTimeout_ShouldReturnMissingAcknowledgement()
    {
        var now = DateTimeOffset.UtcNow;
        var order = CreateOrder(OrderStatus.PendingNew, now.AddSeconds(-15));

        var service = new AnomalyDetectionService();

        var result = service.Detect(order, now);

        Assert.Single(result);
        Assert.Equal(AnomalyType.MissingAcknowledgement, result[0].Type);
    }

    [Fact]
    public void Detect_PendingCancelBeyondTimeout_ShouldReturnStuckAnomaly()
    {
        var now = DateTimeOffset.UtcNow;
        var order = CreateOrder(OrderStatus.PendingCancel, now.AddSeconds(-20));

        var service = new AnomalyDetectionService();

        var result = service.Detect(order, now);

        Assert.Single(result);
        Assert.Equal(AnomalyType.OrderStuckInPending, result[0].Type);
    }

    [Fact]
    public void Detect_PendingNewWithinTimeout_ShouldReturnNoAnomaly()
    {
        var now = DateTimeOffset.UtcNow;
        var order = CreateOrder(OrderStatus.PendingNew, now.AddSeconds(-5));

        var service = new AnomalyDetectionService();

        var result = service.Detect(order, now);

        Assert.Empty(result);
    }

    [Fact]
    public void Detect_PendingCancelWithinTimeout_ShouldReturnNoAnomaly()
    {
        var now = DateTimeOffset.UtcNow;
        var order = CreateOrder(OrderStatus.PendingCancel, now.AddSeconds(-10));

        var service = new AnomalyDetectionService();

        var result = service.Detect(order, now);

        Assert.Empty(result);
    }

    [Fact]
    public void Detect_PendingNewAtExactTimeout_ShouldReturnMissingAcknowledgement()
    {
        var now = DateTimeOffset.UtcNow;
        var order = CreateOrder(OrderStatus.PendingNew, now.AddSeconds(-10));

        var service = new AnomalyDetectionService();

        var result = service.Detect(order, now);

        Assert.Single(result);
        Assert.Equal(AnomalyType.MissingAcknowledgement, result[0].Type);
    }

    [Fact]
    public void Detect_PendingCancelAtExactTimeout_ShouldReturnStuckAnomaly()
    {
        var now = DateTimeOffset.UtcNow;
        var order = CreateOrder(OrderStatus.PendingCancel, now.AddSeconds(-15));

        var service = new AnomalyDetectionService();

        var result = service.Detect(order, now);

        Assert.Single(result);
        Assert.Equal(AnomalyType.OrderStuckInPending, result[0].Type);
    }
}
