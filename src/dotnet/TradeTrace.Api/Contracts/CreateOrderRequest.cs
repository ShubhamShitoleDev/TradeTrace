using TradeTrace.Core.Models;

namespace TradeTrace.Api.Contracts;

public sealed record CreateOrderRequest(
    string OrderId,
    string ClientOrderId,
    string Symbol,
    OrderSide Side,
    decimal Quantity
);
