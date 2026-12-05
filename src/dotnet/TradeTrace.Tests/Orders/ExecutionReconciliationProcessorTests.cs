using TradeTrace.Core.Models;
using TradeTrace.Core.Services;

namespace TradeTrace.Tests.Orders;

public class ExecutionReconciliationProcessorTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 29, 9, 15, 0, TimeSpan.Zero);

    private static Order CreateOrder()
    {
        return new Order(
            "ORD-001",
            "CLIENT-001",
            "SENSEX",
            OrderSide.Buy,
            100m,
            OrderStatus.New,
            0m,
            null,
            CreatedAt,
            CreatedAt
        );
    }

    private static OrderEvent CreateTradeEvent(
        string eventId = "EXEC-001",
        decimal quantity = 40m,
        decimal price = 250.50m
    )
    {
        return new OrderEvent(
            eventId,
            "ORD-001",
            OrderStatus.PartiallyFilled,
            CreatedAt.AddMinutes(1),
            quantity,
            price,
            null,
            ExecutionType.Trade,
            null,
            quantity,
            price
        );
    }

    private static ExecutionReconciliationProcessor CreatePendingCancelProcessor()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var tradeResult = processor.Process(CreateTradeEvent());

        Assert.True(tradeResult.Success, tradeResult.Error);

        var pendingCancelEvent = new OrderEvent(
            "ORDER-CANCEL-REQUEST-001",
            "ORD-001",
            OrderStatus.PendingCancel,
            CreatedAt.AddMinutes(1).AddSeconds(30),
            40m,
            250.50m,
            null
        );

        var cancelRequestResult = processor.Lifecycle.Apply(pendingCancelEvent);

        Assert.True(cancelRequestResult.Success, cancelRequestResult.Error);

        return processor;
    }

    private static OrderEvent CreateCancelEvent(
        string eventId = "CANCEL-001",
        string referenceId = "EXEC-001"
    )
    {
        return new OrderEvent(
            eventId,
            "ORD-001",
            OrderStatus.New,
            CreatedAt.AddMinutes(2),
            0m,
            null,
            "Trade canceled",
            ExecutionType.TradeCancel,
            referenceId
        );
    }

    private static OrderEvent CreateCorrectEvent(
        string eventId = "EXEC-002",
        string referenceId = "EXEC-001",
        decimal quantity = 45m,
        decimal price = 255m
    )
    {
        return new OrderEvent(
            eventId,
            "ORD-001",
            OrderStatus.PartiallyFilled,
            CreatedAt.AddMinutes(2),
            quantity,
            price,
            "Trade corrected",
            ExecutionType.TradeCorrect,
            referenceId,
            quantity,
            price
        );
    }

    [Fact]
    public void Process_Trade_ShouldAddExecutionAndUpdateOrder()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var result = processor.Process(CreateTradeEvent());

        Assert.True(result.Success);
        Assert.Null(result.Error);

        Assert.Single(processor.Ledger.Executions);
        Assert.Equal(40m, processor.Ledger.TotalFilledQuantity);
        Assert.Equal(250.50m, processor.Ledger.AverageFillPrice);

        Assert.Equal(OrderStatus.PartiallyFilled, processor.Lifecycle.CurrentOrder.Status);

        Assert.Equal(40m, processor.Lifecycle.CurrentOrder.FilledQuantity);

        Assert.Equal(250.50m, processor.Lifecycle.CurrentOrder.AverageFillPrice);

        Assert.Single(processor.Lifecycle.Events);
    }

    [Fact]
    public void Process_TradeCancel_ShouldDeactivateExecution()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var tradeResult = processor.Process(CreateTradeEvent());

        Assert.True(tradeResult.Success);

        var cancelResult = processor.Process(CreateCancelEvent());

        Assert.True(cancelResult.Success);

        Assert.Single(processor.Ledger.Executions);
        Assert.False(processor.Ledger.Executions[0].IsActive);

        Assert.Equal(0m, processor.Ledger.TotalFilledQuantity);
        Assert.Null(processor.Ledger.AverageFillPrice);

        Assert.Equal(OrderStatus.New, processor.Lifecycle.CurrentOrder.Status);

        Assert.Equal(0m, processor.Lifecycle.CurrentOrder.FilledQuantity);

        Assert.Equal(2, processor.Lifecycle.Events.Count);
    }

    [Fact]
    public void Process_TradeCorrect_ShouldReplaceExecution()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var tradeResult = processor.Process(CreateTradeEvent());

        Assert.True(tradeResult.Success);

        var correctResult = processor.Process(CreateCorrectEvent());

        Assert.True(correctResult.Success);

        Assert.Equal(2, processor.Ledger.Executions.Count);

        var originalExecution = processor.Ledger.Executions.Single(e =>
            e.ExecutionId == "EXEC-001"
        );

        var correctedExecution = processor.Ledger.Executions.Single(e =>
            e.ExecutionId == "EXEC-002"
        );

        Assert.False(originalExecution.IsActive);
        Assert.True(correctedExecution.IsActive);

        Assert.Equal(45m, processor.Ledger.TotalFilledQuantity);
        Assert.Equal(255m, processor.Ledger.AverageFillPrice);

        Assert.Equal(OrderStatus.PartiallyFilled, processor.Lifecycle.CurrentOrder.Status);

        Assert.Equal(45m, processor.Lifecycle.CurrentOrder.FilledQuantity);

        Assert.Equal(2, processor.Lifecycle.Events.Count);
    }

    [Fact]
    public void Process_InvalidCumQty_ShouldNotModifyOriginalState()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var invalidEvent = CreateTradeEvent(quantity: 40m, price: 250.50m) with
        {
            CumulativeFilledQuantity = 50m,
        };

        var result = processor.Process(invalidEvent);

        Assert.False(result.Success);
        Assert.Contains("CumQty mismatch", result.Error);

        Assert.Empty(processor.Ledger.Executions);
        Assert.Equal(0m, processor.Ledger.TotalFilledQuantity);

        Assert.Empty(processor.Lifecycle.Events);

        Assert.Equal(OrderStatus.New, processor.Lifecycle.CurrentOrder.Status);

        Assert.Equal(0m, processor.Lifecycle.CurrentOrder.FilledQuantity);
    }

    [Fact]
    public void Process_InvalidTradeCorrection_ShouldRollbackChanges()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var tradeResult = processor.Process(CreateTradeEvent());

        Assert.True(tradeResult.Success);

        var invalidCorrection = CreateCorrectEvent() with { CumulativeFilledQuantity = 44m };

        var result = processor.Process(invalidCorrection);

        Assert.False(result.Success);
        Assert.Contains("CumQty mismatch", result.Error);

        // Original execution must remain active.
        var originalExecution = Assert.Single(processor.Ledger.Executions);

        Assert.Equal("EXEC-001", originalExecution.ExecutionId);
        Assert.True(originalExecution.IsActive);

        Assert.Equal(40m, processor.Ledger.TotalFilledQuantity);
        Assert.Equal(250.50m, processor.Ledger.AverageFillPrice);

        // Failed correction must not be recorded.
        Assert.Single(processor.Lifecycle.Events);

        Assert.Equal(40m, processor.Lifecycle.CurrentOrder.FilledQuantity);

        Assert.Equal(OrderStatus.PartiallyFilled, processor.Lifecycle.CurrentOrder.Status);
    }

    [Fact]
    public void Process_DuplicateEvent_ShouldNotModifyState()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var firstResult = processor.Process(CreateTradeEvent());

        Assert.True(firstResult.Success);

        var duplicateResult = processor.Process(CreateTradeEvent());

        Assert.False(duplicateResult.Success);
        Assert.Contains("Duplicate event", duplicateResult.Error);

        Assert.Single(processor.Ledger.Executions);
        Assert.Single(processor.Lifecycle.Events);

        Assert.Equal(40m, processor.Ledger.TotalFilledQuantity);
    }

    [Fact]
    public void Process_TradeCancelWithUnknownReference_ShouldFailWithoutMutation()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var result = processor.Process(CreateCancelEvent(referenceId: "UNKNOWN-EXEC"));

        Assert.False(result.Success);
        Assert.Contains("does not exist or is inactive", result.Error);

        Assert.Empty(processor.Ledger.Executions);
        Assert.Empty(processor.Lifecycle.Events);

        Assert.Equal(OrderStatus.New, processor.Lifecycle.CurrentOrder.Status);
    }

    [Fact]
    public void Process_TradeCorrectWithUnknownReference_ShouldFailWithoutMutation()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var result = processor.Process(CreateCorrectEvent(referenceId: "UNKNOWN-EXEC"));

        Assert.False(result.Success);
        Assert.Contains("does not exist or is inactive", result.Error);

        Assert.Empty(processor.Ledger.Executions);
        Assert.Empty(processor.Lifecycle.Events);

        Assert.Equal(OrderStatus.New, processor.Lifecycle.CurrentOrder.Status);
    }

    [Fact]
    public void Process_CancelAlreadyCancelledExecution_ShouldFailWithoutMutation()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var tradeResult = processor.Process(CreateTradeEvent());
        Assert.True(tradeResult.Success);

        var firstCancel = processor.Process(CreateCancelEvent());
        Assert.True(firstCancel.Success);

        var secondCancel = processor.Process(
            CreateCancelEvent(eventId: "CANCEL-002") with
            {
                OccurredAt = CreatedAt.AddMinutes(3),
            }
        );

        Assert.False(secondCancel.Success);
        Assert.Contains("does not exist or is inactive", secondCancel.Error);

        Assert.Single(processor.Ledger.Executions);
        Assert.False(processor.Ledger.Executions[0].IsActive);

        Assert.Equal(0m, processor.Ledger.TotalFilledQuantity);
        Assert.Equal(2, processor.Lifecycle.Events.Count);
    }

    [Fact]
    public void Process_CancelAfterFullFill_ShouldRecalculateOrder()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var fullFill = CreateTradeEvent(quantity: 100m, price: 250m);

        var tradeResult = processor.Process(fullFill);

        Assert.True(tradeResult.Success);

        Assert.Equal(OrderStatus.Filled, processor.Lifecycle.CurrentOrder.Status);

        var cancelResult = processor.Process(
            CreateCancelEvent() with
            {
                OccurredAt = CreatedAt.AddMinutes(2),
            }
        );

        Assert.True(cancelResult.Success);

        Assert.Equal(OrderStatus.New, processor.Lifecycle.CurrentOrder.Status);

        Assert.Equal(0m, processor.Lifecycle.CurrentOrder.FilledQuantity);
        Assert.Null(processor.Lifecycle.CurrentOrder.AverageFillPrice);

        Assert.Equal(0m, processor.Ledger.TotalFilledQuantity);
        Assert.Null(processor.Ledger.AverageFillPrice);
    }

    [Fact]
    public void Process_MultipleTrades_ShouldCalculateWeightedAveragePrice()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        var firstTrade = CreateTradeEvent(eventId: "EXEC-001", quantity: 30m, price: 100m);

        var firstResult = processor.Process(firstTrade);

        Assert.True(firstResult.Success);

        var secondTrade = CreateTradeEvent(eventId: "EXEC-002", quantity: 20m, price: 130m) with
        {
            CumulativeFilledQuantity = 50m,
            AverageFillPrice = 112m,
            OccurredAt = CreatedAt.AddMinutes(2),
        };

        var secondResult = processor.Process(secondTrade);

        Assert.True(secondResult.Success);

        Assert.Equal(2, processor.Ledger.Executions.Count);
        Assert.Equal(50m, processor.Ledger.TotalFilledQuantity);

        // (30 * 100 + 20 * 130) / 50 = 112
        Assert.Equal(112m, processor.Ledger.AverageFillPrice);

        Assert.Equal(OrderStatus.PartiallyFilled, processor.Lifecycle.CurrentOrder.Status);

        Assert.Equal(50m, processor.Lifecycle.CurrentOrder.FilledQuantity);
        Assert.Equal(112m, processor.Lifecycle.CurrentOrder.AverageFillPrice);
    }

    [Fact]
    public void Process_TradeCancelWhilePendingCancel_ShouldPreservePendingCancel()
    {
        var processor = CreatePendingCancelProcessor();

        var cancelResult = processor.Process(CreateCancelEvent());

        Assert.True(cancelResult.Success, cancelResult.Error);

        Assert.Equal(OrderStatus.PendingCancel, processor.Lifecycle.CurrentOrder.Status);
        Assert.Equal(0m, processor.Lifecycle.CurrentOrder.FilledQuantity);
        Assert.Null(processor.Lifecycle.CurrentOrder.AverageFillPrice);

        Assert.Equal(0m, processor.Ledger.TotalFilledQuantity);
        Assert.Null(processor.Ledger.AverageFillPrice);

        Assert.False(processor.Ledger.Executions.Single().IsActive);
    }

    [Fact]
    public void Process_TradeCorrectWhilePendingCancel_ShouldPreservePendingCancel()
    {
        var processor = CreatePendingCancelProcessor();

        var correctionResult = processor.Process(CreateCorrectEvent());

        Assert.True(correctionResult.Success, correctionResult.Error);

        Assert.Equal(OrderStatus.PendingCancel, processor.Lifecycle.CurrentOrder.Status);
        Assert.Equal(45m, processor.Lifecycle.CurrentOrder.FilledQuantity);
        Assert.Equal(255m, processor.Lifecycle.CurrentOrder.AverageFillPrice);

        Assert.Equal(45m, processor.Ledger.TotalFilledQuantity);
        Assert.Equal(255m, processor.Ledger.AverageFillPrice);

        var executions = processor.Ledger.Executions;

        Assert.Equal(2, executions.Count);
        Assert.False(executions.Single(e => e.ExecutionId == "EXEC-001").IsActive);
        Assert.True(executions.Single(e => e.ExecutionId == "EXEC-002").IsActive);
    }

    [Fact]
    public void Process_FullFillWhilePendingCancel_ShouldBecomeFilled()
    {
        var processor = CreatePendingCancelProcessor();

        var finalTrade = CreateTradeEvent(eventId: "EXEC-002", quantity: 60m, price: 251.50m) with
        {
            CumulativeFilledQuantity = 100m,
            AverageFillPrice = 251.10m,
            OccurredAt = CreatedAt.AddMinutes(3),
        };

        var result = processor.Process(finalTrade);

        Assert.True(result.Success, result.Error);

        Assert.Equal(OrderStatus.Filled, processor.Lifecycle.CurrentOrder.Status);
        Assert.Equal(100m, processor.Lifecycle.CurrentOrder.FilledQuantity);
        Assert.Equal(251.10m, processor.Lifecycle.CurrentOrder.AverageFillPrice);

        Assert.Equal(100m, processor.Ledger.TotalFilledQuantity);
        Assert.Equal(251.10m, processor.Ledger.AverageFillPrice);
    }

    [Fact]
    public void Process_ConcurrentDuplicateEvents_ShouldProcessOnlyOnce()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());
        var tradeEvent = CreateTradeEvent();

        const int concurrentCalls = 20;

        var results = new OrderTransitionResult[concurrentCalls];

        Parallel.For(0, concurrentCalls, index =>
        {
            results[index] = processor.Process(tradeEvent);
        });

        var successfulResults = results.Where(result => result.Success).ToList();
        var failedResults = results.Where(result => !result.Success).ToList();

        Assert.Single(successfulResults);
        Assert.Equal(concurrentCalls - 1, failedResults.Count);

        Assert.All(failedResults, result => Assert.Contains("Duplicate event", result.Error));

        Assert.Single(processor.Ledger.Executions);
        Assert.Single(processor.Lifecycle.Events);

        Assert.Equal(40m, processor.Ledger.TotalFilledQuantity);
        Assert.Equal(40m, processor.Lifecycle.CurrentOrder.FilledQuantity);
    }

    [Fact]
    public void GetSnapshot_ConcurrentWithProcess_ShouldReturnConsistentState()
    {
        var processor = new ExecutionReconciliationProcessor(CreateOrder());

        const int concurrentCalls = 20;
        const int snapshotsPerReader = 100;

        var snapshots = new (
            decimal OrderFilledQuantity,
            decimal TotalFilledQuantity,
            decimal LifecycleFilledQuantity,
            int ExecutionCount,
            int LifecycleEventCount
        )[concurrentCalls * snapshotsPerReader];

        Parallel.For(0, concurrentCalls, index =>
        {
            if (index == 0)
            {
                var result = processor.Process(CreateTradeEvent());

                Assert.True(result.Success, result.Error);
                return;
            }

            for (var i = 0; i < snapshotsPerReader; i++)
            {
                var snapshot = processor.GetSnapshot();

                snapshots[(index - 1) * snapshotsPerReader + i] = (
                    snapshot.Order.FilledQuantity,
                    snapshot.TotalFilledQuantity,
                    snapshot.Lifecycle.CurrentOrder.FilledQuantity,
                    snapshot.Executions.Count,
                    snapshot.Lifecycle.Events.Count
                );
            }
        });

        Assert.All(snapshots, snapshot =>
        {
            Assert.Equal(snapshot.OrderFilledQuantity, snapshot.TotalFilledQuantity);
            Assert.Equal(snapshot.OrderFilledQuantity, snapshot.LifecycleFilledQuantity);
            Assert.Equal(snapshot.ExecutionCount, snapshot.LifecycleEventCount);
        });

        var finalSnapshot = processor.GetSnapshot();

        Assert.Equal(40m, finalSnapshot.Order.FilledQuantity);
        Assert.Equal(40m, finalSnapshot.TotalFilledQuantity);
        Assert.Single(finalSnapshot.Executions);
        Assert.Single(finalSnapshot.Lifecycle.Events);
    }
}
