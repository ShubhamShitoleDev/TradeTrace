using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Orders;

public class CreateOrderTests
{
    [Fact]
    public async Task CreateOrder_ShouldReturnCreatedOrder()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient();

        var request = new
        {
            OrderId = "TEST-ORDER-001",
            ClientOrderId = "CLIENT-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/orders", request);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var order = await response.Content.ReadFromJsonAsync<OrderResponse>();

        Assert.NotNull(order);
        Assert.Equal("TEST-ORDER-001", order.OrderId);
        Assert.Equal("INFY", order.Symbol);
        Assert.Equal(100, order.Quantity);
        Assert.Equal("New", order.Status);
        Assert.Equal(0, order.FilledQuantity);
    }

    private sealed record OrderResponse(
        string OrderId,
        string ClientOrderId,
        string Symbol,
        string Side,
        decimal Quantity,
        string Status,
        decimal FilledQuantity
    );
}
