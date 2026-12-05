using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed class ExecutionReconciliationProcessor
{
    private readonly decimal _averagePriceTolerance;
    private readonly object _syncRoot = new();

    public ExecutionLedger Ledger { get; private set; }

    public OrderLifecycle Lifecycle { get; private set; }

    public ExecutionReconciliationProcessor(
        Order initialOrder,
        decimal averagePriceTolerance = 0.0001m
    )
    {
        ArgumentNullException.ThrowIfNull(initialOrder);

        if (averagePriceTolerance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(averagePriceTolerance));
        }

        _averagePriceTolerance = averagePriceTolerance;

        Ledger = new ExecutionLedger();
        Lifecycle = new OrderLifecycle(initialOrder);
    }

    public (
        Order Order,
        IReadOnlyList<ExecutionRecord> Executions,
        decimal TotalFilledQuantity,
        decimal? AverageFillPrice,
        OrderLifecycle Lifecycle
    ) GetSnapshot()
    {
        lock (_syncRoot)
        {
            return (
                Lifecycle.CurrentOrder,
                Ledger.Executions.ToList().AsReadOnly(),
                Ledger.TotalFilledQuantity,
                Ledger.AverageFillPrice,
                Lifecycle.CreateSnapshot()
            );
        }
    }

    public OrderTransitionResult Process(OrderEvent orderEvent)
    {
        lock (_syncRoot)
        {
            return ProcessCore(orderEvent);
        }
    }

    private OrderTransitionResult ProcessCore(OrderEvent orderEvent)
    {
        ArgumentNullException.ThrowIfNull(orderEvent);

        if (string.IsNullOrWhiteSpace(orderEvent.EventId))
        {
            return OrderTransitionResult.Fail("EventId is required.");
        }

        if (Lifecycle.Events.Any(e => e.EventId == orderEvent.EventId))
        {
            return OrderTransitionResult.Fail($"Duplicate event detected: {orderEvent.EventId}");
        }

        if (orderEvent.OrderId != Lifecycle.CurrentOrder.OrderId)
        {
            return OrderTransitionResult.Fail("Event OrderId does not match the current order.");
        }

        if (
            orderEvent.ExecutionType
            is not (ExecutionType.Trade or ExecutionType.TradeCancel or ExecutionType.TradeCorrect)
        )
        {
            return OrderTransitionResult.Fail("Unsupported execution type for reconciliation.");
        }

        // Create working copies.
        // Original objects remain unchanged until commit.
        var stagedLedger = Ledger.CreateSnapshot();
        var stagedLifecycle = Lifecycle.CreateSnapshot();

        // Apply execution operation to the staged ledger.
        var executionError = ApplyExecution(stagedLedger, orderEvent);

        if (executionError is not null)
        {
            return OrderTransitionResult.Fail(executionError);
        }

        // Calculate authoritative execution totals.
        var calculatedQuantity = stagedLedger.TotalFilledQuantity;

        var calculatedAveragePrice = stagedLedger.AverageFillPrice;

        // Verify FIX CumQty against the execution ledger.
        if (orderEvent.CumulativeFilledQuantity != calculatedQuantity)
        {
            return OrderTransitionResult.Fail(
                $"CumQty mismatch. FIX reports "
                    + $"{orderEvent.CumulativeFilledQuantity}, but ledger calculates "
                    + $"{calculatedQuantity}."
            );
        }

        // Verify FIX AvgPx against the execution ledger.
        if (!AveragePricesMatch(orderEvent.AverageFillPrice, calculatedAveragePrice))
        {
            return OrderTransitionResult.Fail("AvgPx does not match the execution ledger.");
        }

        // Ledger values are authoritative.
        var reconciledEvent = orderEvent with
        {
            CumulativeFilledQuantity = calculatedQuantity,
            AverageFillPrice = calculatedAveragePrice,
        };

        // Apply the reconciled order update to the staged lifecycle.
        var lifecycleResult = stagedLifecycle.ApplyExecutionReconciliation(reconciledEvent);

        if (!lifecycleResult.Success || lifecycleResult.UpdatedOrder is null)
        {
            return lifecycleResult;
        }

        // Commit both staged objects only after every operation succeeds.
        Ledger = stagedLedger;
        Lifecycle = stagedLifecycle;

        return OrderTransitionResult.Ok(Lifecycle.CurrentOrder);
    }

    private static string? ApplyExecution(ExecutionLedger ledger, OrderEvent orderEvent)
    {
        switch (orderEvent.ExecutionType)
        {
            case ExecutionType.Trade:
            {
                if (!HasValidTradeDetails(orderEvent))
                {
                    return "Trade requires positive LastQty and LastPx.";
                }

                var execution = new ExecutionRecord(
                    orderEvent.EventId,
                    orderEvent.OrderId,
                    orderEvent.LastQuantity!.Value,
                    orderEvent.LastPrice!.Value,
                    orderEvent.OccurredAt
                );

                if (!ledger.AddExecution(execution))
                {
                    return "Execution ID already exists.";
                }

                break;
            }

            case ExecutionType.TradeCancel:
            {
                if (string.IsNullOrWhiteSpace(orderEvent.ExecutionReferenceId))
                {
                    return "Trade Cancel requires ExecRefID.";
                }

                var referencedExecution = ledger.Executions.FirstOrDefault(execution =>
                    execution.ExecutionId == orderEvent.ExecutionReferenceId
                );

                if (referencedExecution is null || !referencedExecution.IsActive)
                {
                    return "Referenced execution does not exist or is inactive.";
                }

                if (referencedExecution.OrderId != orderEvent.OrderId)
                {
                    return "Referenced execution belongs to another order.";
                }

                if (!ledger.CancelExecution(orderEvent.ExecutionReferenceId))
                {
                    return "Unable to cancel referenced execution.";
                }

                break;
            }

            case ExecutionType.TradeCorrect:
            {
                if (string.IsNullOrWhiteSpace(orderEvent.ExecutionReferenceId))
                {
                    return "Trade Correct requires ExecRefID.";
                }

                if (!HasValidTradeDetails(orderEvent))
                {
                    return "Trade Correct requires positive LastQty and LastPx.";
                }

                var referencedExecution = ledger.Executions.FirstOrDefault(execution =>
                    execution.ExecutionId == orderEvent.ExecutionReferenceId
                );

                if (referencedExecution is null || !referencedExecution.IsActive)
                {
                    return "Referenced execution does not exist or is inactive.";
                }

                if (referencedExecution.OrderId != orderEvent.OrderId)
                {
                    return "Referenced execution belongs to another order.";
                }

                var correctedExecution = new ExecutionRecord(
                    orderEvent.EventId,
                    orderEvent.OrderId,
                    orderEvent.LastQuantity!.Value,
                    orderEvent.LastPrice!.Value,
                    orderEvent.OccurredAt
                );

                if (!ledger.CorrectExecution(orderEvent.ExecutionReferenceId, correctedExecution))
                {
                    return "Unable to correct referenced execution.";
                }

                break;
            }

            default:
                return "Unsupported execution type.";
        }

        return null;
    }

    private static bool HasValidTradeDetails(OrderEvent orderEvent)
    {
        return orderEvent.LastQuantity is > 0 && orderEvent.LastPrice is > 0;
    }

    private bool AveragePricesMatch(decimal? reportedAverage, decimal? calculatedAverage)
    {
        if (reportedAverage is null || calculatedAverage is null)
        {
            return reportedAverage is null && calculatedAverage is null;
        }

        if (reportedAverage <= 0 || calculatedAverage <= 0)
        {
            return false;
        }

        return Math.Abs(reportedAverage.Value - calculatedAverage.Value) <= _averagePriceTolerance;
    }
}
