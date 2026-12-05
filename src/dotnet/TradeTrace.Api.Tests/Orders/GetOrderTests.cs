using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Orders;

public class GetOrderTests
{
    [Fact]
    public async Task GetOrder_ShouldReturnExistingOrder()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient();

        var createRequest = new
        {
            OrderId = "GET-TEST-001",
            ClientOrderId = "CLIENT-GET-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        // Create order first
        var createResponse = await client.PostAsJsonAsync("/api/orders", createRequest);

        Assert.True(
            createResponse.IsSuccessStatusCode,
            $"Order creation failed: {createResponse.StatusCode}"
        );

        // Act
        var response = await client.GetAsync("/api/orders/GET-TEST-001");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var order = await response.Content.ReadFromJsonAsync<OrderResponse>();

        Assert.NotNull(order);
        Assert.Equal("GET-TEST-001", order.OrderId);
        Assert.Equal("CLIENT-GET-001", order.ClientOrderId);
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
