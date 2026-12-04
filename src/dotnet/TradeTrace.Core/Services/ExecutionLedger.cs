using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed class ExecutionLedger
{
    private readonly List<ExecutionRecord> _executions = [];

    public IReadOnlyList<ExecutionRecord> Executions => _executions.AsReadOnly();

    public decimal TotalFilledQuantity =>
        _executions.Where(execution => execution.IsActive).Sum(execution => execution.Quantity);

    public decimal? AverageFillPrice
    {
        get
        {
            var activeExecutions = _executions.Where(execution => execution.IsActive).ToList();

            var totalQuantity = activeExecutions.Sum(execution => execution.Quantity);

            if (totalQuantity == 0)
                return null;

            var totalValue = activeExecutions.Sum(execution =>
                execution.Quantity * execution.Price
            );

            return totalValue / totalQuantity;
        }
    }

    public bool AddExecution(ExecutionRecord execution)
    {
        ArgumentNullException.ThrowIfNull(execution);

        if (_executions.Any(existing => existing.ExecutionId == execution.ExecutionId))
        {
            return false;
        }

        _executions.Add(execution);
        return true;
    }

    public bool CancelExecution(string executionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executionId);

        var index = _executions.FindIndex(execution => execution.ExecutionId == executionId);

        if (index < 0)
            return false;

        var execution = _executions[index];

        if (!execution.IsActive)
            return false;

        _executions[index] = execution with { IsActive = false };

        return true;
    }

    public bool CorrectExecution(string referenceExecutionId, ExecutionRecord correctedExecution)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenceExecutionId);
        ArgumentNullException.ThrowIfNull(correctedExecution);

        var index = _executions.FindIndex(execution =>
            execution.ExecutionId == referenceExecutionId
        );

        if (index < 0)
            return false;

        var originalExecution = _executions[index];

        if (!originalExecution.IsActive)
            return false;

        if (
            correctedExecution.ExecutionId == referenceExecutionId
            || _executions.Any(execution => execution.ExecutionId == correctedExecution.ExecutionId)
        )
        {
            return false;
        }

        if (correctedExecution.OrderId != originalExecution.OrderId)
            return false;

        if (
            correctedExecution.Quantity <= 0
            || correctedExecution.Price <= 0
            || !correctedExecution.IsActive
        )
        {
            return false;
        }

        _executions[index] = originalExecution with { IsActive = false };

        _executions.Add(correctedExecution);

        return true;
    }

    public ExecutionLedger CreateSnapshot()
    {
        var snapshot = new ExecutionLedger();

        snapshot._executions.AddRange(_executions);

        return snapshot;
    }
}
