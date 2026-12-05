using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Orders;

public class DuplicateOrderTests
{
    [Fact]
    public async Task CreateDuplicateOrder_ShouldReturnConflict()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient();

        var request = new
        {
            OrderId = "DUPLICATE-001",
            ClientOrderId = "CLIENT-DUP-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        // Act
        var firstResponse = await client.PostAsJsonAsync("/api/orders", request);

        var secondResponse = await client.PostAsJsonAsync("/api/orders", request);

        // Assert
        Assert.True(firstResponse.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
    }
}
