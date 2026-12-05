using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed class OrderStateMachine
{
    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus[]> AllowedTransitions =
        new Dictionary<OrderStatus, OrderStatus[]>
        {
            [OrderStatus.Unknown] = [OrderStatus.PendingNew, OrderStatus.New, OrderStatus.Rejected],

            [OrderStatus.PendingNew] =
            [
                OrderStatus.New,
                OrderStatus.Rejected,
                OrderStatus.Canceled,
                OrderStatus.Expired,
            ],

            [OrderStatus.New] =
            [
                OrderStatus.PartiallyFilled,
                OrderStatus.Filled,
                OrderStatus.PendingCancel,
                OrderStatus.Canceled,
                OrderStatus.Rejected,
                OrderStatus.Expired,
            ],

            [OrderStatus.PartiallyFilled] =
            [
                OrderStatus.PartiallyFilled,
                OrderStatus.Filled,
                OrderStatus.PendingCancel,
                OrderStatus.Canceled,
                OrderStatus.Expired,
            ],

            [OrderStatus.PendingCancel] =
            [
                OrderStatus.New,
                OrderStatus.PartiallyFilled,
                OrderStatus.Filled,
                OrderStatus.Canceled,
            ],
        };

    public OrderTransitionResult Apply(Order order, OrderEvent orderEvent)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(orderEvent);

        if (string.IsNullOrWhiteSpace(orderEvent.EventId))
            return OrderTransitionResult.Fail("EventId is required.");

        if (orderEvent.OrderId != order.OrderId)
            return OrderTransitionResult.Fail("Event OrderId does not match the order.");

        if (orderEvent.OccurredAt < order.UpdatedAt)
            return OrderTransitionResult.Fail(
                "Event timestamp cannot be earlier than the order update time."
            );

        if (
            orderEvent.CumulativeFilledQuantity < order.FilledQuantity
            || orderEvent.CumulativeFilledQuantity > order.Quantity
        )
        {
            return OrderTransitionResult.Fail("Invalid cumulative filled quantity.");
        }

        if (
            !AllowedTransitions.TryGetValue(order.Status, out var allowedStatuses)
            || !allowedStatuses.Contains(orderEvent.Status)
        )
        {
            return OrderTransitionResult.Fail(
                $"Invalid transition: {order.Status} -> {orderEvent.Status}."
            );
        }

        var filledQuantity = orderEvent.CumulativeFilledQuantity;

        if (orderEvent.Status == OrderStatus.New && filledQuantity != 0)
            return OrderTransitionResult.Fail("New order cannot have filled quantity.");

        if (
            orderEvent.Status == OrderStatus.PartiallyFilled
            && (filledQuantity <= 0 || filledQuantity >= order.Quantity)
        )
        {
            return OrderTransitionResult.Fail(
                "Partially filled order must have a partial quantity."
            );
        }

        if (orderEvent.Status == OrderStatus.Filled && filledQuantity != order.Quantity)
        {
            return OrderTransitionResult.Fail(
                "Filled order must have its entire quantity executed."
            );
        }

        var averageFillPrice = orderEvent.AverageFillPrice;

        if (filledQuantity > 0 && (averageFillPrice is null || averageFillPrice <= 0))
        {
            return OrderTransitionResult.Fail(
                "Average fill price is required for executed quantity."
            );
        }

        if (filledQuantity == 0 && averageFillPrice is not null)
            return OrderTransitionResult.Fail(
                "Average fill price cannot exist without executed quantity."
            );

        var updatedOrder = new Order(
            order.OrderId,
            order.ClientOrderId,
            order.Symbol,
            order.Side,
            order.Quantity,
            orderEvent.Status,
            filledQuantity,
            averageFillPrice,
            order.CreatedAt,
            orderEvent.OccurredAt
        );

        return OrderTransitionResult.Ok(updatedOrder);
    }

    public OrderTransitionResult ApplyExecutionReconciliation(Order order, OrderEvent orderEvent)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(orderEvent);

        if (string.IsNullOrWhiteSpace(orderEvent.EventId))
            return OrderTransitionResult.Fail("EventId is required.");

        if (orderEvent.OrderId != order.OrderId)
            return OrderTransitionResult.Fail("Event OrderId does not match the order.");

        if (orderEvent.OccurredAt < order.UpdatedAt)
            return OrderTransitionResult.Fail(
                "Event timestamp cannot be earlier than the order update time."
            );

        // Reconciliation is only allowed for orders that can have
        // their execution totals recalculated.
        if (
            order.Status
            is not (
                OrderStatus.New
                or OrderStatus.PartiallyFilled
                or OrderStatus.Filled
                or OrderStatus.PendingCancel
            )
        )
        {
            return OrderTransitionResult.Fail(
                $"Execution reconciliation is not allowed for {order.Status} orders."
            );
        }

        var filledQuantity = orderEvent.CumulativeFilledQuantity;
        var averageFillPrice = orderEvent.AverageFillPrice;

        if (filledQuantity < 0 || filledQuantity > order.Quantity)
            return OrderTransitionResult.Fail("Invalid cumulative filled quantity.");

        OrderStatus reconciledStatus;

        // Preserve PendingCancel while the order is not fully filled.
        // A full execution completes the order, so Filled takes precedence.
        if (order.Status == OrderStatus.PendingCancel && filledQuantity < order.Quantity)
        {
            reconciledStatus = OrderStatus.PendingCancel;
        }
        else if (filledQuantity == 0)
        {
            reconciledStatus = OrderStatus.New;

            if (averageFillPrice is not null)
                return OrderTransitionResult.Fail(
                    "Average fill price cannot exist without executed quantity."
                );
        }
        else if (filledQuantity < order.Quantity)
        {
            reconciledStatus = OrderStatus.PartiallyFilled;

            if (averageFillPrice is null || averageFillPrice <= 0)
                return OrderTransitionResult.Fail(
                    "Average fill price is required for executed quantity."
                );
        }
        else
        {
            reconciledStatus = OrderStatus.Filled;

            if (averageFillPrice is null || averageFillPrice <= 0)
                return OrderTransitionResult.Fail(
                    "Average fill price is required for executed quantity."
                );
        }

        var updatedOrder = new Order(
            order.OrderId,
            order.ClientOrderId,
            order.Symbol,
            order.Side,
            order.Quantity,
            reconciledStatus,
            filledQuantity,
            averageFillPrice,
            order.CreatedAt,
            orderEvent.OccurredAt
        );

        return OrderTransitionResult.Ok(updatedOrder);
    }
}
