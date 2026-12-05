using TradeTrace.Core.Models;
using TradeTrace.Core.Services;

namespace TradeTrace.Tests.Orders;

public class OrderLifecycleTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 29, 9, 15, 0, TimeSpan.Zero);

    private static Order CreateOrder()
    {
        return new Order(
            "ORD-001",
            "CLIENT-001",
            "SENSEX",
            OrderSide.Buy,
            100,
            OrderStatus.New,
            0,
            null,
            CreatedAt,
            CreatedAt
        );
    }

    private static OrderEvent CreatePartialFillEvent(string eventId = "EVT-001")
    {
        return new OrderEvent(
            eventId,
            "ORD-001",
            OrderStatus.PartiallyFilled,
            CreatedAt.AddSeconds(5),
            40,
            250.50m,
            null
        );
    }

    [Fact]
    public void Apply_ValidEvent_ShouldUpdateOrderAndSaveEvent()
    {
        var lifecycle = new OrderLifecycle(CreateOrder());
        var orderEvent = CreatePartialFillEvent();

        var result = lifecycle.Apply(orderEvent);

        Assert.True(result.Success);
        Assert.Equal(OrderStatus.PartiallyFilled, lifecycle.CurrentOrder.Status);
        Assert.Equal(40, lifecycle.CurrentOrder.FilledQuantity);
        Assert.Single(lifecycle.Events);
    }

    [Fact]
    public void Apply_DuplicateEvent_ShouldReject()
    {
        var lifecycle = new OrderLifecycle(CreateOrder());
        var orderEvent = CreatePartialFillEvent();

        var firstResult = lifecycle.Apply(orderEvent);
        var secondResult = lifecycle.Apply(orderEvent);

        Assert.True(firstResult.Success);
        Assert.False(secondResult.Success);
        Assert.Contains("Duplicate event", secondResult.Error);
        Assert.Single(lifecycle.Events);
        Assert.Equal(40, lifecycle.CurrentOrder.FilledQuantity);
    }

    [Fact]
    public void Apply_InvalidEvent_ShouldNotSaveEvent()
    {
        var lifecycle = new OrderLifecycle(CreateOrder());

        var invalidEvent = new OrderEvent(
            "EVT-002",
            "ORD-001",
            OrderStatus.Filled,
            CreatedAt.AddSeconds(5),
            40,
            250.50m,
            null
        );

        var result = lifecycle.Apply(invalidEvent);

        Assert.False(result.Success);
        Assert.Empty(lifecycle.Events);
        Assert.Equal(OrderStatus.New, lifecycle.CurrentOrder.Status);
        Assert.Equal(0, lifecycle.CurrentOrder.FilledQuantity);
    }

    [Fact]
    public void Apply_FailedEventId_ShouldBeAvailableForRetry()
    {
        var lifecycle = new OrderLifecycle(CreateOrder());

        var invalidEvent = new OrderEvent(
            "EVT-003",
            "ORD-001",
            OrderStatus.Filled,
            CreatedAt.AddSeconds(5),
            40,
            250.50m,
            null
        );

        var failedResult = lifecycle.Apply(invalidEvent);

        var validEvent = new OrderEvent(
            "EVT-003",
            "ORD-001",
            OrderStatus.PartiallyFilled,
            CreatedAt.AddSeconds(5),
            40,
            250.50m,
            null
        );

        var retryResult = lifecycle.Apply(validEvent);

        Assert.False(failedResult.Success);
        Assert.True(retryResult.Success);
        Assert.Single(lifecycle.Events);
        Assert.Equal(40, lifecycle.CurrentOrder.FilledQuantity);
    }

    [Fact]
    public void Replay_ValidEvents_ShouldRecreateFinalOrder()
    {
        var initialOrder = CreateOrder();

        var events = new[]
        {
            new OrderEvent(
                "EVT-101",
                "ORD-001",
                OrderStatus.PartiallyFilled,
                CreatedAt.AddSeconds(5),
                40,
                250.50m,
                null
            ),
            new OrderEvent(
                "EVT-102",
                "ORD-001",
                OrderStatus.PartiallyFilled,
                CreatedAt.AddSeconds(10),
                70,
                251.00m,
                null
            ),
            new OrderEvent(
                "EVT-103",
                "ORD-001",
                OrderStatus.Filled,
                CreatedAt.AddSeconds(15),
                100,
                252.00m,
                null
            ),
        };

        var result = OrderLifecycle.Replay(initialOrder, events);

        Assert.True(result.Success);
        Assert.NotNull(result.FinalOrder);
        Assert.Equal(3, result.ProcessedEventCount);
        Assert.Equal(OrderStatus.Filled, result.FinalOrder.Status);
        Assert.Equal(100, result.FinalOrder.FilledQuantity);
        Assert.Equal(252.00m, result.FinalOrder.AverageFillPrice);
    }

    [Fact]
    public void Replay_DuplicateEvent_ShouldFail()
    {
        var initialOrder = CreateOrder();
        var firstEvent = CreatePartialFillEvent("EVT-201");

        var events = new[] { firstEvent, firstEvent };

        var result = OrderLifecycle.Replay(initialOrder, events);

        Assert.False(result.Success);
        Assert.Null(result.FinalOrder);
        Assert.Equal(1, result.ProcessedEventCount);
        Assert.Contains("Duplicate event", result.Error);
    }

    [Fact]
    public void Replay_InvalidEvent_ShouldFailWithoutFinalOrder()
    {
        var initialOrder = CreateOrder();

        var events = new[]
        {
            CreatePartialFillEvent("EVT-301"),
            new OrderEvent(
                "EVT-302",
                "ORD-001",
                OrderStatus.Filled,
                CreatedAt.AddSeconds(10),
                50,
                250.50m,
                null
            ),
        };

        var result = OrderLifecycle.Replay(initialOrder, events);

        Assert.False(result.Success);
        Assert.Null(result.FinalOrder);
        Assert.Equal(1, result.ProcessedEventCount);
    }

    [Fact]
    public void Apply_ValidEvent_ShouldCaptureResultingOrderSnapshot()
    {
        var lifecycle = new OrderLifecycle(CreateOrder());
        var orderEvent = CreatePartialFillEvent();

        var result = lifecycle.Apply(orderEvent);

        Assert.True(result.Success);
        Assert.Single(lifecycle.EventSnapshots);

        var snapshot = lifecycle.EventSnapshots[0];

        Assert.Equal("EVT-001", snapshot.Event.EventId);
        Assert.Equal(OrderStatus.PartiallyFilled, snapshot.ResultingOrder.Status);
        Assert.Equal(40, snapshot.ResultingOrder.FilledQuantity);
    }

    [Fact]
    public void ApplyExecutionReconciliation_ShouldCaptureResultingOrderSnapshot()
    {
        var lifecycle = new OrderLifecycle(CreateOrder());

        var orderEvent = new OrderEvent(
            "EXEC-001",
            "ORD-001",
            OrderStatus.Unknown,
            CreatedAt.AddSeconds(5),
            40,
            250.50m,
            null,
            ExecutionType.Trade,
            null,
            40,
            250.50m
        );

        var result = lifecycle.ApplyExecutionReconciliation(orderEvent);

        Assert.True(result.Success);
        Assert.Single(lifecycle.EventSnapshots);

        var snapshot = lifecycle.EventSnapshots[0];

        Assert.Equal(OrderStatus.PartiallyFilled, snapshot.ResultingOrder.Status);
        Assert.Equal(40, snapshot.ResultingOrder.FilledQuantity);
    }

    [Fact]
    public void CreateSnapshot_ShouldPreserveHistoricalEventSnapshots()
    {
        var lifecycle = new OrderLifecycle(CreateOrder());

        lifecycle.Apply(CreatePartialFillEvent());

        var snapshot = lifecycle.CreateSnapshot();

        Assert.Single(snapshot.Events);
        Assert.Single(snapshot.EventSnapshots);

        Assert.Equal(lifecycle.EventSnapshots[0], snapshot.EventSnapshots[0]);

        Assert.Equal(OrderStatus.PartiallyFilled, snapshot.EventSnapshots[0].ResultingOrder.Status);
    }
}
