using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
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

    [Fact]
    public async Task ProcessFixMessage_WithInvalidChecksum_ShouldNotConsumeSequenceNumber()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient();

        var invalidRequest = new { RawMessage = "8=FIX.4.4\u00019=5\u000135=8\u000110=000\u0001" };

        var orderRequest = new
        {
            OrderId = "INVALID-FIX-ORDER-001",
            ClientOrderId = "CLIENT-INVALID-FIX-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        var createResponse = await client.PostAsJsonAsync("/api/orders", orderRequest);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        // Build a valid FIX message using sequence number 1.
        const char soh = '\u0001';

        var timestamp = DateTime
            .UtcNow.AddMinutes(1)
            .ToString("yyyyMMdd-HH:mm:ss", CultureInfo.InvariantCulture);

        var body =
            $"35=8{soh}"
            + $"34=1{soh}"
            + $"49=EXCHANGE{soh}"
            + $"56=TRADETRACE{soh}"
            + $"52={timestamp}{soh}"
            + $"17=INVALID-FIX-EXEC-001{soh}"
            + $"37=INVALID-FIX-ORDER-001{soh}"
            + $"39=1{soh}"
            + $"150=F{soh}"
            + $"14=40{soh}"
            + $"6=250.50{soh}"
            + $"32=40{soh}"
            + $"31=250.50{soh}"
            + $"60={timestamp}{soh}";

        var bodyLength = Encoding.ASCII.GetByteCount(body);

        var header = $"8=FIX.4.4{soh}9={bodyLength}{soh}";

        var messageWithoutChecksum = header + body;

        var checksum =
            Encoding.ASCII.GetBytes(messageWithoutChecksum).Sum(value => (int)value) % 256;

        var validRawMessage = messageWithoutChecksum + $"10={checksum:000}{soh}";

        var validRequest = new { RawMessage = validRawMessage };

        // Act 1: Send invalid message.
        var invalidResponse = await client.PostAsJsonAsync(
            "/api/fix/execution-reports",
            invalidRequest
        );

        // Act 2: Send valid message using the same sequence number.
        var validResponse = await client.PostAsJsonAsync(
            "/api/fix/execution-reports",
            validRequest
        );

        var validResponseBody = await validResponse.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        Assert.True(
            validResponse.StatusCode == HttpStatusCode.OK,
            $"Valid FIX message failed: {validResponseBody}"
        );
    }
}
