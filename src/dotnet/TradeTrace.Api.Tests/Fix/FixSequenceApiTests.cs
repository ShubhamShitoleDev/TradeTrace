using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Fix;

public class FixSequenceApiTests
{
    [Fact]
    public async Task ProcessFixMessages_GapDetectedThenRecovered_ShouldProcessInOrder()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var orderRequest = new
        {
            OrderId = "FIX-SEQUENCE-ORDER-001",
            ClientOrderId = "CLIENT-SEQUENCE-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        var createResponse = await client.PostAsJsonAsync("/api/orders", orderRequest);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var trade1Time = DateTime.UtcNow.AddMinutes(2);
        var trade2Time = trade1Time.AddMinutes(1);

        // Build sequence 1 message.
        var trade1Body =
            $"35=8\u0001"
            + $"34=1\u0001"
            + $"49=EXCHANGE\u0001"
            + $"56=TRADETRACE\u0001"
            + $"52={FormatTimestamp(trade1Time)}\u0001"
            + $"17=SEQUENCE-EXEC-001\u0001"
            + $"37=FIX-SEQUENCE-ORDER-001\u0001"
            + $"39=1\u0001"
            + $"150=F\u0001"
            + $"14=40\u0001"
            + $"6=250.50\u0001"
            + $"32=40\u0001"
            + $"31=250.50\u0001"
            + $"60={FormatTimestamp(trade1Time)}\u0001";

        // Build sequence 2 message.
        var trade2Body =
            $"35=8\u0001"
            + $"34=2\u0001"
            + $"49=EXCHANGE\u0001"
            + $"56=TRADETRACE\u0001"
            + $"52={FormatTimestamp(trade2Time)}\u0001"
            + $"17=SEQUENCE-EXEC-002\u0001"
            + $"37=FIX-SEQUENCE-ORDER-001\u0001"
            + $"39=1\u0001"
            + $"150=F\u0001"
            + $"14=80\u0001"
            + $"6=250.50\u0001"
            + $"32=40\u0001"
            + $"31=250.50\u0001"
            + $"60={FormatTimestamp(trade2Time)}\u0001";

        var trade1Request = new { RawMessage = BuildFixMessage(trade1Body) };

        var trade2Request = new { RawMessage = BuildFixMessage(trade2Body) };

        // Step 1: Send sequence 2 before sequence 1.
        var gapResponse = await client.PostAsJsonAsync("/api/fix/execution-reports", trade2Request);

        var gapBody = await gapResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, gapResponse.StatusCode);

        using (var gapDocument = JsonDocument.Parse(gapBody))
        {
            var gap = gapDocument.RootElement;

            Assert.Equal("GapDetected", gap.GetProperty("error").GetString());

            Assert.Equal(1, gap.GetProperty("expectedSequenceNumber").GetInt32());

            Assert.Equal(2, gap.GetProperty("receivedSequenceNumber").GetInt32());

            Assert.Equal(1, gap.GetProperty("missingFrom").GetInt32());

            Assert.Equal(1, gap.GetProperty("missingTo").GetInt32());
        }

        // Step 2: Send missing sequence 1.
        var firstResponse = await client.PostAsJsonAsync(
            "/api/fix/execution-reports",
            trade1Request
        );

        var firstBody = await firstResponse.Content.ReadAsStringAsync();

        Assert.True(
            firstResponse.StatusCode == HttpStatusCode.OK,
            $"Sequence 1 failed: {firstBody}"
        );

        // Step 3: Retry sequence 2.
        var secondResponse = await client.PostAsJsonAsync(
            "/api/fix/execution-reports",
            trade2Request
        );

        var secondBody = await secondResponse.Content.ReadAsStringAsync();

        Assert.True(
            secondResponse.StatusCode == HttpStatusCode.OK,
            $"Sequence 2 retry failed: {secondBody}"
        );

        // Step 4: Verify final order and execution ledger.
        using var finalDocument = JsonDocument.Parse(secondBody);

        var root = finalDocument.RootElement;
        var order = root.GetProperty("order");
        var executions = root.GetProperty("executions");

        Assert.Equal("Accepted", root.GetProperty("sequenceStatus").GetString());

        Assert.Equal(2, root.GetProperty("sequenceNumber").GetInt32());

        Assert.Equal(80, order.GetProperty("filledQuantity").GetInt32());

        Assert.Equal(80, root.GetProperty("totalFilledQuantity").GetInt32());

        Assert.Equal(2, executions.GetArrayLength());
    }

    private static string FormatTimestamp(DateTime timestamp)
    {
        return timestamp.ToString("yyyyMMdd-HH:mm:ss", CultureInfo.InvariantCulture);
    }

    private static string BuildFixMessage(string body)
    {
        var bodyLength = Encoding.ASCII.GetByteCount(body);

        var header = $"8=FIX.4.4\u00019={bodyLength}\u0001";

        var messageWithoutChecksum = header + body;

        var checksum =
            Encoding.ASCII.GetBytes(messageWithoutChecksum).Sum(value => (int)value) % 256;

        return messageWithoutChecksum + $"10={checksum:000}\u0001";
    }

    [Fact]
    public async Task ProcessFixMessages_ConcurrentRequests_ShouldPreserveSequenceIntegrity()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var orderRequest = new
        {
            OrderId = "FIX-CONCURRENT-ORDER-001",
            ClientOrderId = "CLIENT-CONCURRENT-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        var createResponse = await client.PostAsJsonAsync("/api/orders", orderRequest);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var trade1Time = DateTime.UtcNow.AddMinutes(2);
        var trade2Time = trade1Time.AddMinutes(1);

        var trade1Body =
            $"35=8\u0001"
            + $"34=1\u0001"
            + $"49=CONCURRENT-EXCHANGE\u0001"
            + $"56=TRADETRACE\u0001"
            + $"52={FormatTimestamp(trade1Time)}\u0001"
            + $"17=CONCURRENT-EXEC-001\u0001"
            + $"37=FIX-CONCURRENT-ORDER-001\u0001"
            + $"39=1\u0001"
            + $"150=F\u0001"
            + $"14=40\u0001"
            + $"6=250.50\u0001"
            + $"32=40\u0001"
            + $"31=250.50\u0001"
            + $"60={FormatTimestamp(trade1Time)}\u0001";

        var trade2Body =
            $"35=8\u0001"
            + $"34=2\u0001"
            + $"49=CONCURRENT-EXCHANGE\u0001"
            + $"56=TRADETRACE\u0001"
            + $"52={FormatTimestamp(trade2Time)}\u0001"
            + $"17=CONCURRENT-EXEC-002\u0001"
            + $"37=FIX-CONCURRENT-ORDER-001\u0001"
            + $"39=1\u0001"
            + $"150=F\u0001"
            + $"14=80\u0001"
            + $"6=250.50\u0001"
            + $"32=40\u0001"
            + $"31=250.50\u0001"
            + $"60={FormatTimestamp(trade2Time)}\u0001";

        var trade1Request = new { RawMessage = BuildFixMessage(trade1Body) };
        var trade2Request = new { RawMessage = BuildFixMessage(trade2Body) };

        // Act: Send both messages concurrently.
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync("/api/fix/execution-reports", trade1Request),
            client.PostAsJsonAsync("/api/fix/execution-reports", trade2Request)
        );

        var firstResponse = responses[0];
        var secondResponse = responses[1];

        // Assert: Sequence 1 must be accepted.
        var firstBody = await firstResponse.Content.ReadAsStringAsync();

        Assert.True(
            firstResponse.StatusCode == HttpStatusCode.OK,
            $"Sequence 1 failed: {firstBody}"
        );

        // Sequence 2 may be accepted directly or rejected with a gap,
        // depending on which concurrent request acquires the session lock first.
        if (secondResponse.StatusCode == HttpStatusCode.Conflict)
        {
            var gapBody = await secondResponse.Content.ReadAsStringAsync();

            using var gapDocument = JsonDocument.Parse(gapBody);

            Assert.Equal("GapDetected", gapDocument.RootElement.GetProperty("error").GetString());

            // Retry sequence 2 after sequence 1 has been processed.
            secondResponse = await client.PostAsJsonAsync(
                "/api/fix/execution-reports",
                trade2Request
            );
        }

        var secondBody = await secondResponse.Content.ReadAsStringAsync();

        Assert.True(
            secondResponse.StatusCode == HttpStatusCode.OK,
            $"Sequence 2 failed: {secondBody}"
        );

        // Verify final reconciled state.
        using var finalDocument = JsonDocument.Parse(secondBody);

        var root = finalDocument.RootElement;
        var order = root.GetProperty("order");
        var executions = root.GetProperty("executions");

        Assert.Equal("Accepted", root.GetProperty("sequenceStatus").GetString());

        Assert.Equal(2, root.GetProperty("sequenceNumber").GetInt32());

        Assert.Equal(80, order.GetProperty("filledQuantity").GetInt32());

        Assert.Equal(80, root.GetProperty("totalFilledQuantity").GetInt32());

        Assert.Equal(2, executions.GetArrayLength());
    }
}
