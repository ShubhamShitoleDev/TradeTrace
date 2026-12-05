
using TradeTrace.Infrastructure.Protocols.Fix.Models;
using TradeTrace.Infrastructure.Protocols.Fix.Services;

namespace TradeTrace.Tests.Parsing;

public class FixSessionSequenceTrackerTests
{
    private readonly FixSessionSequenceTracker _tracker = new();

    [Fact]
    public void Check_ExpectedSequence_ShouldAcceptAndAdvance()
    {
        var first = _tracker.Check(CreateMessage(1));

        Assert.Equal(FixSequenceStatus.Accepted, first.Status);
        Assert.Equal(1, first.ExpectedSequenceNumber);

        var second = _tracker.Check(CreateMessage(2));

        Assert.Equal(FixSequenceStatus.Accepted, second.Status);
        Assert.Equal(2, second.ExpectedSequenceNumber);
    }

    [Fact]
    public void Check_HigherSequence_ShouldDetectGap()
    {
        var result = _tracker.Check(CreateMessage(3));

        Assert.Equal(FixSequenceStatus.GapDetected, result.Status);
        Assert.Equal(1, result.ExpectedSequenceNumber);
        Assert.Equal(3, result.ReceivedSequenceNumber);
        Assert.Equal(1, result.MissingFrom);
        Assert.Equal(2, result.MissingTo);
    }

    [Fact]
    public void Check_LowerSequence_ShouldRejectAsDuplicateOrOutOfOrder()
    {
        _tracker.Check(CreateMessage(1));
        _tracker.Check(CreateMessage(2));

        var result = _tracker.Check(CreateMessage(1));

        Assert.Equal(
            FixSequenceStatus.DuplicateOrOutOfOrder,
            result.Status
        );

        Assert.Equal(3, result.ExpectedSequenceNumber);
    }

    [Fact]
    public void Check_DifferentSessions_ShouldMaintainIndependentSequences()
    {
        var firstSession = _tracker.Check(
            CreateMessage(1, "SENDER-A", "TARGET")
        );

        var secondSession = _tracker.Check(
            CreateMessage(1, "SENDER-B", "TARGET")
        );

        Assert.Equal(FixSequenceStatus.Accepted, firstSession.Status);
        Assert.Equal(FixSequenceStatus.Accepted, secondSession.Status);
    }

    private static FixMessage CreateMessage(
        int sequenceNumber,
        string sender = "EXCHANGE",
        string target = "TRADETRACE"
    )
    {
        return new FixMessage(
            "FIX.4.4",
            100,
            "8",
            sequenceNumber,
            sender,
            target,
            DateTimeOffset.UtcNow,
            "000",
            Array.Empty<FixField>()
        );
    }
}

