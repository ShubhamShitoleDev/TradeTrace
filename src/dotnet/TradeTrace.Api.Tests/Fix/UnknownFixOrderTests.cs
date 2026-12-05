using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Fix;

public class UnknownFixOrderTests
{
    [Fact]
    public async Task ProcessFixMessage_WithUnknownOrder_ShouldReturnNotFound()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient();

        var body =
            "35=8\u0001"
            + "34=1\u0001"
            + "49=EXCHANGE\u0001"
            + "56=TRADETRACE\u0001"
            + "52=20261205-10:00:00\u0001"
            + "17=UNKNOWN-EXEC-001\u0001"
            + "37=UNKNOWN-ORDER-001\u0001"
            + "39=1\u0001"
            + "150=F\u0001"
            + "14=40\u0001"
            + "6=250.50\u0001"
            + "32=40\u0001"
            + "31=250.50\u0001"
            + "60=20261205-10:00:00\u0001";

        var header = $"8=FIX.4.4\u00019={System.Text.Encoding.ASCII.GetByteCount(body)}\u0001";

        var messageWithoutChecksum = header + body;

        var checksum =
            System.Text.Encoding.ASCII.GetBytes(messageWithoutChecksum).Sum(value => value) % 256;

        var rawMessage = messageWithoutChecksum + $"10={checksum:000}\u0001";

        var request = new { RawMessage = rawMessage };

        // Act
        var response = await client.PostAsJsonAsync("/api/fix/execution-reports", request);

        // Assert first request
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        // Retry the exact same FIX message.
        var retryResponse = await client.PostAsJsonAsync("/api/fix/execution-reports", request);

        // The session sequence was already consumed by the first request.
        Assert.Equal(HttpStatusCode.Conflict, retryResponse.StatusCode);
    }
}
