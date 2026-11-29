
namespace TradeTrace.Core.Models;

public sealed class Order
{
    public string OrderId { get; }
    public string ClientOrderId { get; }
    public string Symbol { get; }
    public OrderSide Side { get; }
    public decimal Quantity { get; }
    public OrderStatus Status { get; }
    public decimal FilledQuantity { get; }
    public decimal? AverageFillPrice { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; }

    public Order(
        string orderId,
        string clientOrderId,
        string symbol,
        OrderSide side,
        decimal quantity,
        OrderStatus status,
        decimal filledQuantity,
        decimal? averageFillPrice,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderId);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientOrderId);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));

        if (filledQuantity < 0 || filledQuantity > quantity)
            throw new ArgumentOutOfRangeException(nameof(filledQuantity));

        if (averageFillPrice is < 0)
            throw new ArgumentOutOfRangeException(nameof(averageFillPrice));

        if (updatedAt < createdAt)
            throw new ArgumentException(
                "UpdatedAt cannot be earlier than CreatedAt.");

        OrderId = orderId;
        ClientOrderId = clientOrderId;
        Symbol = symbol;
        Side = side;
        Quantity = quantity;
        Status = status;
        FilledQuantity = filledQuantity;
        AverageFillPrice = averageFillPrice;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }
}
