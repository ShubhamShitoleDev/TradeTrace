using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Fix;

public class FixTradeCorrectTests
{
    [Fact]
    public async Task ProcessFixTradeCorrect_ShouldReplaceOriginalExecution()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var orderRequest = new
        {
            OrderId = "FIX-CORRECT-ORDER-001",
            ClientOrderId = "CLIENT-FIX-CORRECT-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        var createResponse = await client.PostAsJsonAsync("/api/orders", orderRequest);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var tradeTime = DateTime.UtcNow.AddMinutes(2);
        var correctionTime = tradeTime.AddMinutes(1);

        var tradeTimestamp = tradeTime.ToString("yyyyMMdd-HH:mm:ss", CultureInfo.InvariantCulture);

        var correctionTimestamp = correctionTime.ToString(
            "yyyyMMdd-HH:mm:ss",
            CultureInfo.InvariantCulture
        );

        // Step 1: Process original Trade.
        var tradeBody =
            $"35=8\u0001"
            + $"34=1\u0001"
            + $"49=EXCHANGE\u0001"
            + $"56=TRADETRACE\u0001"
            + $"52={tradeTimestamp}\u0001"
            + $"17=FIX-CORRECT-ORIGINAL-001\u0001"
            + $"37=FIX-CORRECT-ORDER-001\u0001"
            + $"39=1\u0001"
            + $"150=F\u0001"
            + $"14=40\u0001"
            + $"6=250.50\u0001"
            + $"32=40\u0001"
            + $"31=250.50\u0001"
            + $"60={tradeTimestamp}\u0001";

        var tradeResponse = await client.PostAsJsonAsync(
            "/api/fix/execution-reports",
            new { RawMessage = BuildFixMessage(tradeBody) }
        );

        var tradeResponseBody = await tradeResponse.Content.ReadAsStringAsync();

        Assert.True(
            tradeResponse.StatusCode == HttpStatusCode.OK,
            $"Original trade failed: {tradeResponseBody}"
        );

        // Step 2: Process Trade Correct.
        var correctionBody =
            $"35=8\u0001"
            + $"34=2\u0001"
            + $"49=EXCHANGE\u0001"
            + $"56=TRADETRACE\u0001"
            + $"52={correctionTimestamp}\u0001"
            + $"17=FIX-CORRECT-EVENT-001\u0001"
            + $"37=FIX-CORRECT-ORDER-001\u0001"
            + $"39=1\u0001"
            + $"150=G\u0001"
            + $"14=45\u0001"
            + $"6=255\u0001"
            + $"19=FIX-CORRECT-ORIGINAL-001\u0001"
            + $"32=45\u0001"
            + $"31=255\u0001"
            + $"60={correctionTimestamp}\u0001";

        var correctionResponse = await client.PostAsJsonAsync(
            "/api/fix/execution-reports",
            new { RawMessage = BuildFixMessage(correctionBody) }
        );

        var correctionResponseBody = await correctionResponse.Content.ReadAsStringAsync();

        Console.WriteLine("========== ORIGINAL TRADE ==========");
        Console.WriteLine(tradeResponseBody);

        Console.WriteLine("========== TRADE CORRECTION ==========");
        Console.WriteLine(correctionResponseBody);

        // Step 3: Verify correction response.
        Assert.True(
            correctionResponse.StatusCode == HttpStatusCode.OK,
            $"Trade correction failed: {correctionResponseBody}"
        );

        using var document = JsonDocument.Parse(correctionResponseBody);

        var root = document.RootElement;
        var order = root.GetProperty("order");
        var executions = root.GetProperty("executions");

        Assert.Equal("PartiallyFilled", order.GetProperty("status").GetString());
        Assert.Equal(45, order.GetProperty("filledQuantity").GetInt32());
        Assert.Equal(255m, order.GetProperty("averageFillPrice").GetDecimal());

        Assert.Equal(45, root.GetProperty("totalFilledQuantity").GetInt32());
        Assert.Equal(255m, root.GetProperty("averageFillPrice").GetDecimal());

        Assert.Equal(2, executions.GetArrayLength());

        var originalExecution = executions
            .EnumerateArray()
            .Single(e => e.GetProperty("executionId").GetString() == "FIX-CORRECT-ORIGINAL-001");

        var correctedExecution = executions
            .EnumerateArray()
            .Single(e => e.GetProperty("executionId").GetString() == "FIX-CORRECT-EVENT-001");

        Assert.False(originalExecution.GetProperty("isActive").GetBoolean());
        Assert.True(correctedExecution.GetProperty("isActive").GetBoolean());

        Assert.Equal(40, originalExecution.GetProperty("quantity").GetInt32());
        Assert.Equal(45, correctedExecution.GetProperty("quantity").GetInt32());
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
}
