using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Fix;

public class InvalidFixMessageTests
{
    [Fact]
    public async Task ProcessFixMessage_WithInvalidChecksum_ShouldReturnBadRequest()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient();

        var request = new { RawMessage = "8=FIX.4.4\u00019=5\u000135=8\u000110=000\u0001" };

        // Act
        var response = await client.PostAsJsonAsync("/api/fix/execution-reports", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
