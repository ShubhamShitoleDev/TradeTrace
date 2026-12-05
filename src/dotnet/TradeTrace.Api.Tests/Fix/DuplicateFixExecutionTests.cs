using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Fix;

public class DuplicateFixExecutionTests
{
    [Fact]
    public async Task ProcessDuplicateFixMessage_ShouldReturnConflict()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        // Create an order
        var orderRequest = new
        {
            OrderId = "DUP-FIX-ORDER-001",
            ClientOrderId = "CLIENT-DUP-FIX-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        var createResponse = await client.PostAsJsonAsync("/api/orders", orderRequest);

        var createBody = await createResponse.Content.ReadAsStringAsync();

        Assert.True(
            createResponse.StatusCode == HttpStatusCode.Created,
            $"Order creation failed: {createBody}"
        );

        // Generate timestamp safely after order creation
        var executionTime = DateTime.UtcNow.AddMinutes(1);

        var fixTimestamp = executionTime.ToString(
            "yyyyMMdd-HH:mm:ss",
            CultureInfo.InvariantCulture
        );

        const char soh = '\u0001';

        // Build FIX Execution Report
        var body =
            $"35=8{soh}"
            + $"34=1{soh}"
            + $"49=EXCHANGE{soh}"
            + $"56=TRADETRACE{soh}"
            + $"52={fixTimestamp}{soh}"
            + $"17=DUP-FIX-EXEC-001{soh}"
            + $"37=DUP-FIX-ORDER-001{soh}"
            + $"39=1{soh}"
            + $"150=F{soh}"
            + $"14=40{soh}"
            + $"6=250.50{soh}"
            + $"32=40{soh}"
            + $"31=250.50{soh}"
            + $"60={fixTimestamp}{soh}";

        // Calculate BodyLength
        var bodyLength = Encoding.ASCII.GetByteCount(body);

        var header = $"8=FIX.4.4\u00019={bodyLength}\u0001";

        var messageWithoutChecksum = header + body;

        // Calculate CheckSum
        var checksum =
            Encoding.ASCII.GetBytes(messageWithoutChecksum).Sum(value => (int)value) % 256;

        var rawMessage = messageWithoutChecksum + $"10={checksum:000}\u0001";

        var request = new { RawMessage = rawMessage };

        // First execution
        var firstResponse = await client.PostAsJsonAsync("/api/fix/execution-reports", request);

        var firstBody = await firstResponse.Content.ReadAsStringAsync();

        // Send exact same FIX message again
        var secondResponse = await client.PostAsJsonAsync("/api/fix/execution-reports", request);

        var secondBody = await secondResponse.Content.ReadAsStringAsync();

        // Diagnostic output
        Console.WriteLine("========== FIRST REQUEST ==========");
        Console.WriteLine($"Status: {firstResponse.StatusCode}");
        Console.WriteLine($"Response: {firstBody}");

        Console.WriteLine("========== SECOND REQUEST ==========");
        Console.WriteLine($"Status: {secondResponse.StatusCode}");
        Console.WriteLine($"Response: {secondBody}");

        // Assert first execution succeeds
        Assert.True(
            firstResponse.StatusCode == HttpStatusCode.OK,
            $"First FIX execution failed: {firstBody}"
        );

        // Same session sequence number must be rejected
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);

        // Send same ExecID with a new FIX session sequence number
        var duplicateBody = body.Replace($"34=1{soh}", $"34=2{soh}", StringComparison.Ordinal);

        var duplicateMessageWithoutChecksum = header + duplicateBody;

        var duplicateChecksum =
            Encoding.ASCII.GetBytes(duplicateMessageWithoutChecksum).Sum(value => (int)value) % 256;

        var duplicateRawMessage =
            duplicateMessageWithoutChecksum + $"10={duplicateChecksum:000}\u0001";

        var executionDuplicateResponse = await client.PostAsJsonAsync(
            "/api/fix/execution-reports",
            new { RawMessage = duplicateRawMessage }
        );

        var executionDuplicateBody = await executionDuplicateResponse.Content.ReadAsStringAsync();

        Console.WriteLine("========== EXECUTION DUPLICATE ==========");
        Console.WriteLine($"Status: {executionDuplicateResponse.StatusCode}");
        Console.WriteLine($"Response: {executionDuplicateBody}");

        // Same ExecID with a new sequence number must be rejected
        Assert.Equal(HttpStatusCode.BadRequest, executionDuplicateResponse.StatusCode);
    }
}
