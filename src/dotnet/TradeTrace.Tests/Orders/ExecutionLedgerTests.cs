using TradeTrace.Core.Models;
using TradeTrace.Core.Services;
using Xunit;

namespace TradeTrace.Tests.Orders;

public class ExecutionLedgerTests
{
    private readonly ExecutionLedger _ledger = new();

    private static ExecutionRecord CreateExecution(
        string executionId,
        decimal quantity,
        decimal price
    )
    {
        return new ExecutionRecord(executionId, "ORD-001", quantity, price, DateTimeOffset.UtcNow);
    }

    [Fact]
    public void AddExecution_ShouldAddExecution()
    {
        var execution = CreateExecution("EXEC-001", 40m, 250m);

        var result = _ledger.AddExecution(execution);

        Assert.True(result);
        Assert.Single(_ledger.Executions);
        Assert.Equal(40m, _ledger.TotalFilledQuantity);
    }

    [Fact]
    public void AddExecution_ShouldRejectDuplicateExecutionId()
    {
        var execution = CreateExecution("EXEC-001", 40m, 250m);

        _ledger.AddExecution(execution);

        var result = _ledger.AddExecution(execution);

        Assert.False(result);
        Assert.Single(_ledger.Executions);
    }

    [Fact]
    public void CancelExecution_ShouldDeactivateExecution()
    {
        var execution = CreateExecution("EXEC-001", 40m, 250m);
        _ledger.AddExecution(execution);

        var result = _ledger.CancelExecution("EXEC-001");

        Assert.True(result);
        Assert.False(_ledger.Executions[0].IsActive);
        Assert.Equal(0m, _ledger.TotalFilledQuantity);
        Assert.Null(_ledger.AverageFillPrice);
    }

    [Fact]
    public void CancelExecution_ShouldReturnFalse_WhenExecutionDoesNotExist()
    {
        var result = _ledger.CancelExecution("UNKNOWN");

        Assert.False(result);
    }

    [Fact]
    public void CancelExecution_ShouldReturnFalse_WhenAlreadyCancelled()
    {
        var execution = CreateExecution("EXEC-001", 40m, 250m);
        _ledger.AddExecution(execution);

        _ledger.CancelExecution("EXEC-001");

        var result = _ledger.CancelExecution("EXEC-001");

        Assert.False(result);
    }

    [Fact]
    public void CancelExecution_ShouldRecalculateFilledQuantityAndAveragePrice()
    {
        _ledger.AddExecution(CreateExecution("EXEC-001", 40m, 250m));

        _ledger.AddExecution(CreateExecution("EXEC-002", 60m, 300m));

        _ledger.CancelExecution("EXEC-001");

        Assert.Equal(60m, _ledger.TotalFilledQuantity);
        Assert.Equal(300m, _ledger.AverageFillPrice);
        Assert.Equal(2, _ledger.Executions.Count);
    }

    [Fact]
    public void CorrectExecution_ShouldDeactivateOriginalAndAddReplacement()
    {
        _ledger.AddExecution(CreateExecution("EXEC-001", 40m, 250m));

        var corrected = CreateExecution("EXEC-003", 45m, 255m);

        var result = _ledger.CorrectExecution("EXEC-001", corrected);

        Assert.True(result);
        Assert.Equal(2, _ledger.Executions.Count);
        Assert.False(_ledger.Executions[0].IsActive);
        Assert.True(_ledger.Executions[1].IsActive);
        Assert.Equal("EXEC-003", _ledger.Executions[1].ExecutionId);
    }

    [Fact]
    public void CorrectExecution_ShouldRecalculateQuantityAndAveragePrice()
    {
        _ledger.AddExecution(CreateExecution("EXEC-001", 40m, 250m));

        _ledger.AddExecution(CreateExecution("EXEC-002", 50m, 260m));

        var corrected = CreateExecution("EXEC-003", 45m, 255m);

        var result = _ledger.CorrectExecution("EXEC-001", corrected);

        Assert.True(result);
        Assert.Equal(95m, _ledger.TotalFilledQuantity);

        var expectedAverage = (45m * 255m + 50m * 260m) / 95m;

        Assert.Equal(expectedAverage, _ledger.AverageFillPrice);
    }

    [Fact]
    public void CorrectExecution_ShouldReturnFalse_WhenOriginalDoesNotExist()
    {
        var corrected = CreateExecution("EXEC-002", 45m, 255m);

        var result = _ledger.CorrectExecution("UNKNOWN", corrected);

        Assert.False(result);
        Assert.Empty(_ledger.Executions);
    }

    [Fact]
    public void CorrectExecution_ShouldReturnFalse_WhenOriginalIsInactive()
    {
        _ledger.AddExecution(CreateExecution("EXEC-001", 40m, 250m));

        _ledger.CancelExecution("EXEC-001");

        var corrected = CreateExecution("EXEC-002", 45m, 255m);

        var result = _ledger.CorrectExecution("EXEC-001", corrected);

        Assert.False(result);
        Assert.Single(_ledger.Executions);
    }

    [Fact]
    public void CorrectExecution_ShouldRejectDuplicateExecutionId()
    {
        _ledger.AddExecution(CreateExecution("EXEC-001", 40m, 250m));

        _ledger.AddExecution(CreateExecution("EXEC-002", 50m, 260m));

        var corrected = CreateExecution("EXEC-002", 45m, 255m);

        var result = _ledger.CorrectExecution("EXEC-001", corrected);

        Assert.False(result);
        Assert.Equal(2, _ledger.Executions.Count);
        Assert.True(_ledger.Executions[0].IsActive);
    }
}
