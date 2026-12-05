using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Orders;

public class GetUnknownOrderTests
{
    [Fact]
    public async Task GetUnknownOrder_ShouldReturn404NotFound()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/orders/UNKNOWN-ORDER-001");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
