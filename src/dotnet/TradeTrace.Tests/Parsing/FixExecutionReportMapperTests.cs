
using System;
using System.Collections.Generic;
using System.Linq;
using TradeTrace.Core.Models;
using TradeTrace.Infrastructure.Protocols.Fix.Mapping;
using TradeTrace.Infrastructure.Protocols.Fix.Models;
using Xunit;

namespace TradeTrace.Tests.Parsing;

public class FixExecutionReportMapperTests
{
    private static readonly DateTimeOffset SendingTime =
        new(2026, 11, 30, 10, 15, 0, TimeSpan.Zero);

    private readonly FixExecutionReportMapper _mapper = new();

    private static List<FixField> CreateValidFields()
{
    return
    [
        new FixField(17, "EXEC-001"),
        new FixField(37, "ORD-001"),
        new FixField(39, "1"),
        new FixField(150, "F"),
        new FixField(14, "40"),
        new FixField(6, "250.50"),
        new FixField(32, "40"),
        new FixField(31, "250.50"),
        new FixField(60, "20261130-10:15:30"),
        new FixField(58, "Partial execution")
    ];
}

    private static FixMessage CreateMessage(
        List<FixField>? fields = null,
        string messageType = "8")
    {
        return new FixMessage(
            "FIX.4.4",
            100,
            messageType,
            1,
            "SENDER",
            "TARGET",
            SendingTime,
            "123",
            fields ?? CreateValidFields());
    }

    [Fact]
    public void Map_ValidExecutionReport_ShouldReturnOrderEvent()
    {
        var result = _mapper.Map(CreateMessage());

        Assert.True(result.Success);
        Assert.NotNull(result.OrderEvent);

        Assert.Equal("EXEC-001", result.OrderEvent.EventId);
        Assert.Equal("ORD-001", result.OrderEvent.OrderId);
        Assert.Equal(OrderStatus.PartiallyFilled, result.OrderEvent.Status);
        Assert.Equal(ExecutionType.Trade, result.OrderEvent.ExecutionType);
        Assert.Equal(40m, result.OrderEvent.CumulativeFilledQuantity);
        Assert.Equal(250.50m, result.OrderEvent.AverageFillPrice);
        Assert.Equal("Partial execution", result.OrderEvent.Reason);

        Assert.Equal(
            new DateTimeOffset(2026, 11, 30, 10, 15, 30, TimeSpan.Zero),
            result.OrderEvent.OccurredAt);
    }

    [Fact]
    public void Map_NonExecutionReport_ShouldFail()
    {
        var result = _mapper.Map(CreateMessage(messageType: "D"));

        Assert.False(result.Success);
        Assert.Null(result.OrderEvent);
        Assert.Contains("Expected 35=8", result.Error);
    }

    [Fact]
    public void Map_MissingRequiredTag_ShouldFail()
    {
        var fields = CreateValidFields()
            .Where(field => field.Tag != 17)
            .ToList();

        var result = _mapper.Map(CreateMessage(fields));

        Assert.False(result.Success);
        Assert.Null(result.OrderEvent);
        Assert.Contains("17", result.Error);
    }

    [Fact]
    public void Map_MissingExecType_ShouldFail()
    {
        var fields = CreateValidFields()
            .Where(field => field.Tag != 150)
            .ToList();

        var result = _mapper.Map(CreateMessage(fields));

        Assert.False(result.Success);
        Assert.Contains("150", result.Error);
    }

    [Fact]
    public void Map_UnsupportedExecType_ShouldFail()
    {
        var fields = CreateValidFields()
            .Select(field =>
                field.Tag == 150
                    ? new FixField(150, "Z")
                    : field)
            .ToList();

        var result = _mapper.Map(CreateMessage(fields));

        Assert.False(result.Success);
        Assert.Contains("Unsupported FIX ExecType", result.Error);
    }

    [Fact]
    public void Map_UnsupportedOrderStatus_ShouldFail()
    {
        var fields = CreateValidFields()
            .Select(field =>
                field.Tag == 39
                    ? new FixField(39, "3")
                    : field)
            .ToList();

        var result = _mapper.Map(CreateMessage(fields));

        Assert.False(result.Success);
        Assert.Contains("Unsupported FIX OrdStatus", result.Error);
    }

    [Fact]
    public void Map_DuplicateExecIdTag_ShouldFail()
    {
        var fields = CreateValidFields();
        fields.Add(new FixField(17, "EXEC-002"));

        var result = _mapper.Map(CreateMessage(fields));

        Assert.False(result.Success);
        Assert.Contains("Duplicate FIX tag", result.Error);
    }

    [Fact]
    public void Map_InvalidTransactionTime_ShouldFail()
    {
        var fields = CreateValidFields()
            .Select(field =>
                field.Tag == 60
                    ? new FixField(60, "INVALID-TIME")
                    : field)
            .ToList();

        var result = _mapper.Map(CreateMessage(fields));

        Assert.False(result.Success);
        Assert.Contains("Invalid transaction time", result.Error);
    }

    [Fact]
    public void Map_MissingTransactionTime_ShouldUseSendingTime()
    {
        var fields = CreateValidFields()
            .Where(field => field.Tag != 60)
            .ToList();

        var result = _mapper.Map(CreateMessage(fields));

        Assert.True(result.Success);
        Assert.NotNull(result.OrderEvent);
        Assert.Equal(SendingTime, result.OrderEvent.OccurredAt);
    }


[Fact]
public void Map_TradeCorrect_ShouldMapReferenceAndExecutionDetails()
{
    var fields = CreateValidFields()
        .Select(field => field.Tag switch
        {
            150 => new FixField(150, "G"),
            32 => new FixField(32, "45"),
            31 => new FixField(31, "255.50"),
            _ => field
        })
        .ToList();

    fields.Add(new FixField(19, "EXEC-ORIGINAL"));

    var result = _mapper.Map(CreateMessage(fields));

    Assert.True(result.Success, result.Error);
    Assert.NotNull(result.OrderEvent);

    Assert.Equal(
        ExecutionType.TradeCorrect,
        result.OrderEvent.ExecutionType);

    Assert.Equal(
        "EXEC-ORIGINAL",
        result.OrderEvent.ExecutionReferenceId);

    Assert.Equal(45m, result.OrderEvent.LastQuantity);
    Assert.Equal(255.50m, result.OrderEvent.LastPrice);
}

[Fact]
public void Map_TradeCancel_ShouldMapReferenceId()
{
    var fields = CreateValidFields();

    fields.Add(new FixField(19, "EXEC-ORIGINAL"));

    fields = fields
        .Select(field =>
            field.Tag == 150
                ? new FixField(150, "H")
                : field)
        .ToList();

    var result = _mapper.Map(CreateMessage(fields));

    Assert.True(result.Success, result.Error);
    Assert.NotNull(result.OrderEvent);

    Assert.Equal(
        ExecutionType.TradeCancel,
        result.OrderEvent.ExecutionType);

    Assert.Equal(
        "EXEC-ORIGINAL",
        result.OrderEvent.ExecutionReferenceId);
}

[Fact]
public void Map_TradeCorrect_WithoutExecRefId_ShouldFail()
{
    var fields = CreateValidFields();

    fields = fields
        .Select(field =>
            field.Tag == 150
                ? new FixField(150, "G")
                : field)
        .ToList();

    var result = _mapper.Map(CreateMessage(fields));

    Assert.False(result.Success);
    Assert.Contains("ExecRefID", result.Error);
}

[Fact]
public void Map_TradeCancel_WithoutExecRefId_ShouldFail()
{
    var fields = CreateValidFields()
        .Select(field =>
            field.Tag == 150
                ? new FixField(150, "H")
                : field)
        .ToList();

    var result = _mapper.Map(CreateMessage(fields));

    Assert.False(result.Success);
    Assert.Contains("ExecRefID", result.Error);
}

[Fact]
public void Map_TradeCorrect_WithoutLastQuantityAndPrice_ShouldFail()
{
   var fields = CreateValidFields()
    .Where(field => field.Tag != 31 && field.Tag != 32)
    .ToList();

fields.Add(new FixField(19, "EXEC-ORIGINAL"));

fields = fields
    .Select(field =>
        field.Tag == 150
            ? new FixField(150, "G")
            : field)
    .ToList();

    var result = _mapper.Map(CreateMessage(fields));

    Assert.False(result.Success);
    Assert.Contains("LastQty", result.Error);
}

[Fact]
public void Map_LastQuantityWithoutLastPrice_ShouldFail()
{
    var fields = CreateValidFields()
        .Where(field => field.Tag != 31)
        .ToList();

    var result = _mapper.Map(CreateMessage(fields));

    Assert.False(result.Success);
    Assert.Contains("must be provided together", result.Error);
}

}
