using TradeTrace.Core.Models;
using TradeTrace.Core.Services;

namespace TradeTrace.Tests.Orders;

public class OrderStateMachineTests
{
    private readonly OrderStateMachine _stateMachine = new();

    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 29, 9, 15, 0, TimeSpan.Zero);

    private static Order CreateOrder(
        OrderStatus status = OrderStatus.New,
        decimal filledQuantity = 0,
        decimal? averageFillPrice = null
    )
    {
        return new Order(
            "ORD-001",
            "CLIENT-001",
            "SENSEX",
            OrderSide.Buy,
            100,
            status,
            filledQuantity,
            averageFillPrice,
            CreatedAt,
            CreatedAt
        );
    }

    [Fact]
    public void Apply_PartialFill_ShouldUpdateOrder()
    {
        var order = CreateOrder();

        var orderEvent = new OrderEvent(
            "EVT-001",
            "ORD-001",
            OrderStatus.PartiallyFilled,
            CreatedAt.AddSeconds(5),
            40,
            250.50m,
            null
        );

        var result = _stateMachine.Apply(order, orderEvent);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.UpdatedOrder);
        Assert.Equal(OrderStatus.PartiallyFilled, result.UpdatedOrder.Status);
        Assert.Equal(40, result.UpdatedOrder.FilledQuantity);
        Assert.Equal(250.50m, result.UpdatedOrder.AverageFillPrice);

        Assert.Equal(OrderStatus.New, order.Status);
        Assert.Equal(0, order.FilledQuantity);
    }

    [Fact]
    public void Apply_FilledOrder_ShouldAcceptFullQuantity()
    {
        var order = CreateOrder(OrderStatus.PartiallyFilled, 40, 250.50m);

        var orderEvent = new OrderEvent(
            "EVT-002",
            "ORD-001",
            OrderStatus.Filled,
            CreatedAt.AddSeconds(10),
            100,
            251.25m,
            null
        );

        var result = _stateMachine.Apply(order, orderEvent);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.UpdatedOrder);
        Assert.Equal(OrderStatus.Filled, result.UpdatedOrder.Status);
        Assert.Equal(100, result.UpdatedOrder.FilledQuantity);
    }

    [Fact]
    public void Apply_FilledToNew_ShouldRejectTransition()
    {
        var order = CreateOrder(OrderStatus.Filled, 100, 250.50m);

        var orderEvent = new OrderEvent(
            "EVT-003",
            "ORD-001",
            OrderStatus.New,
            CreatedAt.AddSeconds(15),
            100,
            250.50m,
            null
        );

        var result = _stateMachine.Apply(order, orderEvent);

        Assert.False(result.Success);
        Assert.Null(result.UpdatedOrder);
        Assert.Contains("Invalid transition", result.Error);
    }

    [Fact]
    public void Apply_EventForDifferentOrder_ShouldReject()
    {
        var order = CreateOrder();

        var orderEvent = new OrderEvent(
            "EVT-004",
            "ORD-999",
            OrderStatus.PartiallyFilled,
            CreatedAt.AddSeconds(5),
            40,
            250.50m,
            null
        );

        var result = _stateMachine.Apply(order, orderEvent);

        Assert.False(result.Success);
        Assert.Null(result.UpdatedOrder);
        Assert.Contains("does not match", result.Error);
    }

    [Fact]
    public void Apply_OverfilledQuantity_ShouldReject()
    {
        var order = CreateOrder();

        var orderEvent = new OrderEvent(
            "EVT-005",
            "ORD-001",
            OrderStatus.Filled,
            CreatedAt.AddSeconds(5),
            120,
            250.50m,
            null
        );

        var result = _stateMachine.Apply(order, orderEvent);

        Assert.False(result.Success);
        Assert.Null(result.UpdatedOrder);
        Assert.Contains("Invalid cumulative filled quantity", result.Error);
    }

    [Fact]
    public void Apply_ZeroQuantityPartialFill_ShouldReject()
    {
        var order = CreateOrder();

        var orderEvent = new OrderEvent(
            "EVT-006",
            "ORD-001",
            OrderStatus.PartiallyFilled,
            CreatedAt.AddSeconds(5),
            0,
            null,
            null
        );

        var result = _stateMachine.Apply(order, orderEvent);

        Assert.False(result.Success);
        Assert.Null(result.UpdatedOrder);
        Assert.Contains("partial quantity", result.Error);
    }

    [Fact]
    public void ApplyExecutionReconciliation_PendingCancelWithZeroFill_ShouldPreservePendingCancel()
    {
        var order = CreateOrder(OrderStatus.PendingCancel, 40, 250.50m);

        var orderEvent = new OrderEvent(
            "EVT-007",
            "ORD-001",
            OrderStatus.New,
            CreatedAt.AddSeconds(10),
            0,
            null,
            null
        );

        var result = _stateMachine.ApplyExecutionReconciliation(order, orderEvent);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.UpdatedOrder);
        Assert.Equal(OrderStatus.PendingCancel, result.UpdatedOrder.Status);
        Assert.Equal(0, result.UpdatedOrder.FilledQuantity);
        Assert.Null(result.UpdatedOrder.AverageFillPrice);
    }

    [Fact]
    public void ApplyExecutionReconciliation_PendingCancelWithPartialFill_ShouldPreservePendingCancel()
    {
        var order = CreateOrder(OrderStatus.PendingCancel, 40, 250.50m);

        var orderEvent = new OrderEvent(
            "EVT-008",
            "ORD-001",
            OrderStatus.PartiallyFilled,
            CreatedAt.AddSeconds(10),
            45,
            255.00m,
            null
        );

        var result = _stateMachine.ApplyExecutionReconciliation(order, orderEvent);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.UpdatedOrder);
        Assert.Equal(OrderStatus.PendingCancel, result.UpdatedOrder.Status);
        Assert.Equal(45, result.UpdatedOrder.FilledQuantity);
        Assert.Equal(255.00m, result.UpdatedOrder.AverageFillPrice);
    }

    [Fact]
    public void ApplyExecutionReconciliation_PendingCancelWithFullFill_ShouldBecomeFilled()
    {
        var order = CreateOrder(OrderStatus.PendingCancel, 40, 250.50m);

        var orderEvent = new OrderEvent(
            "EVT-009",
            "ORD-001",
            OrderStatus.Filled,
            CreatedAt.AddSeconds(10),
            100,
            252.00m,
            null
        );

        var result = _stateMachine.ApplyExecutionReconciliation(order, orderEvent);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.UpdatedOrder);
        Assert.Equal(OrderStatus.Filled, result.UpdatedOrder.Status);
        Assert.Equal(100, result.UpdatedOrder.FilledQuantity);
        Assert.Equal(252.00m, result.UpdatedOrder.AverageFillPrice);
    }
}
