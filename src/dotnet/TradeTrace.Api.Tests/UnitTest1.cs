using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests;

public class HealthEndpointTests
{
    [Fact]
    public async Task HealthEndpoint_ShouldReturn200OK()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/health");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }
}
