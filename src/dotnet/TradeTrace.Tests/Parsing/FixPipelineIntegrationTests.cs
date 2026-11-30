
using TradeTrace.Core.Models;
using TradeTrace.Core.Services;
using TradeTrace.Infrastructure.Parsing;
using TradeTrace.Infrastructure.Protocols.Fix.Mapping;
using Xunit;

namespace TradeTrace.Tests.Parsing;

public class FixPipelineIntegrationTests
{
    private readonly FixParser _parser = new();
    private readonly FixExecutionReportMapper _mapper = new();

    [Fact]
    public void ProcessFixExecutionReport_ShouldUpdateOrderLifecycle()
    {
        // Arrange: Create a valid synthetic FIX Execution Report.
        var rawMessage = FixMessageBuilder.Build(
            "35=8",
            "34=2",
            "49=EXCHANGE",
            "56=TRADETRACE",
            "52=20261130-10:15:00",
            "17=EXEC-001",
            "37=ORD-001",
            "39=1",
            "150=F",
            "14=40",
            "6=250.50",
            "60=20261130-10:15:30",
            "58=Partial execution"
        );

        var initialOrder = new Order(
            "ORD-001",
            "CLIENT-001",
            "SENSEX",
            OrderSide.Buy,
            100,
            OrderStatus.New,
            0,
            null,
            new DateTimeOffset(
                2026, 11, 30, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(
                2026, 11, 30, 10, 0, 0, TimeSpan.Zero));

        var lifecycle = new OrderLifecycle(initialOrder);

        // Act 1: Parse raw FIX message.
        var parseResult = _parser.Parse(rawMessage);

        Assert.True(
            parseResult.Success,
            parseResult.Error ?? "FIX parsing failed.");

        Assert.NotNull(parseResult.Message);

        // Act 2: Map FIX message to domain event.
        var mappingResult = _mapper.Map(parseResult.Message);

        Assert.True(
            mappingResult.Success,
            mappingResult.Error ?? "FIX mapping failed.");

        Assert.NotNull(mappingResult.OrderEvent);

        // Act 3: Apply event to order lifecycle.
        var transitionResult =
            lifecycle.Apply(mappingResult.OrderEvent);

        // Assert: Verify final order state.
        Assert.True(
            transitionResult.Success,
            transitionResult.Error ?? "Order transition failed.");

        Assert.Equal(
            OrderStatus.PartiallyFilled,
            lifecycle.CurrentOrder.Status);

        Assert.Equal(
            40m,
            lifecycle.CurrentOrder.FilledQuantity);

        Assert.Equal(
            250.50m,
            lifecycle.CurrentOrder.AverageFillPrice);

        // Verify execution type is preserved in lifecycle history.
        Assert.Single(lifecycle.Events);

        Assert.Equal(
            ExecutionType.Trade,
            lifecycle.Events[0].ExecutionType);

        Assert.Equal(
            "EXEC-001",
            lifecycle.Events[0].EventId);

        Assert.Equal(
            "ORD-001",
            lifecycle.CurrentOrder.OrderId);
    }
}
