using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeTrace.Api.Tests.Fix;

public class FixTradeCancelTests
{
    [Fact]
    public async Task ProcessFixTradeCancel_ShouldDeactivateOriginalExecution()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var orderRequest = new
        {
            OrderId = "FIX-CANCEL-ORDER-001",
            ClientOrderId = "CLIENT-FIX-CANCEL-001",
            Symbol = "INFY",
            Side = "Buy",
            Quantity = 100,
        };

        var createResponse = await client.PostAsJsonAsync("/api/orders", orderRequest);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        // Generate timestamps after order creation
        var tradeTime = DateTime.UtcNow.AddMinutes(2);
        var cancelTime = tradeTime.AddMinutes(1);

        var tradeTimestamp = tradeTime.ToString("yyyyMMdd-HH:mm:ss", CultureInfo.InvariantCulture);

        var cancelTimestamp = cancelTime.ToString(
            "yyyyMMdd-HH:mm:ss",
            CultureInfo.InvariantCulture
        );

        // Step 1: Process original Trade execution
        var tradeBody =
            $"35=8\u0001"
            + $"34=1\u0001"
            + $"49=EXCHANGE\u0001"
            + $"56=TRADETRACE\u0001"
            + $"52={tradeTimestamp}\u0001"
            + $"17=FIX-CANCEL-ORIGINAL-001\u0001"
            + $"37=FIX-CANCEL-ORDER-001\u0001"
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

        // Step 2: Process Trade Cancel
        var cancelBody =
            $"35=8\u0001"
            + $"34=2\u0001"
            + $"49=EXCHANGE\u0001"
            + $"56=TRADETRACE\u0001"
            + $"52={cancelTimestamp}\u0001"
            + $"17=FIX-CANCEL-EVENT-001\u0001"
            + $"37=FIX-CANCEL-ORDER-001\u0001"
            + $"39=0\u0001"
            + $"150=H\u0001"
            + $"14=0\u0001"
            + $"6=0\u0001"
            + $"19=FIX-CANCEL-ORIGINAL-001\u0001"
            + $"60={cancelTimestamp}\u0001";

        var cancelResponse = await client.PostAsJsonAsync(
            "/api/fix/execution-reports",
            new { RawMessage = BuildFixMessage(cancelBody) }
        );

        var cancelResponseBody = await cancelResponse.Content.ReadAsStringAsync();

        Console.WriteLine("========== TRADE RESPONSE ==========");
        Console.WriteLine(tradeResponseBody);

        Console.WriteLine("========== CANCEL RESPONSE ==========");
        Console.WriteLine(cancelResponseBody);

        // Step 3: Verify cancellation response
        Assert.True(
            cancelResponse.StatusCode == HttpStatusCode.OK,
            $"Trade cancellation failed: {cancelResponseBody}"
        );

        using var document = JsonDocument.Parse(cancelResponseBody);

        var root = document.RootElement;
        var order = root.GetProperty("order");
        var executions = root.GetProperty("executions");

        Assert.Equal("New", order.GetProperty("status").GetString());

        Assert.Equal(0, order.GetProperty("filledQuantity").GetInt32());

        Assert.Equal(0, root.GetProperty("totalFilledQuantity").GetInt32());

        Assert.Equal(1, executions.GetArrayLength());

        Assert.False(executions[0].GetProperty("isActive").GetBoolean());

        Assert.Equal(
            "FIX-CANCEL-ORIGINAL-001",
            executions[0].GetProperty("executionId").GetString()
        );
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
