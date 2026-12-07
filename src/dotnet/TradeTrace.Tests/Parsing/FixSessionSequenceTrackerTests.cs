using System.Collections.Concurrent;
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

        Assert.Equal(FixSequenceStatus.DuplicateOrOutOfOrder, result.Status);

        Assert.Equal(3, result.ExpectedSequenceNumber);
    }

    [Fact]
    public void Check_DifferentSessions_ShouldMaintainIndependentSequences()
    {
        var firstSession = _tracker.Check(CreateMessage(1, "SENDER-A", "TARGET"));

        var secondSession = _tracker.Check(CreateMessage(1, "SENDER-B", "TARGET"));

        Assert.Equal(FixSequenceStatus.Accepted, firstSession.Status);
        Assert.Equal(FixSequenceStatus.Accepted, secondSession.Status);
    }

    [Fact]
    public void Check_GapRecovery_ShouldAcceptMessagesInCorrectOrder()
    {
        var gapResult = _tracker.Check(CreateMessage(3));

        Assert.Equal(FixSequenceStatus.GapDetected, gapResult.Status);

        var first = _tracker.Check(CreateMessage(1));
        var second = _tracker.Check(CreateMessage(2));
        var third = _tracker.Check(CreateMessage(3));

        Assert.Equal(FixSequenceStatus.Accepted, first.Status);
        Assert.Equal(FixSequenceStatus.Accepted, second.Status);
        Assert.Equal(FixSequenceStatus.Accepted, third.Status);

        Assert.Equal(3, third.ExpectedSequenceNumber);
    }

    [Fact]
    public async Task Check_ConcurrentSameSequence_ShouldAcceptOnlyOneMessage()
    {
        const int messageCount = 32;

        var tasks = Enumerable
            .Range(0, messageCount)
            .Select(_ => Task.Run(() => _tracker.Check(CreateMessage(1))));

        var results = await Task.WhenAll(tasks);

        var acceptedCount = results.Count(result => result.Status == FixSequenceStatus.Accepted);

        var rejectedCount = results.Count(result =>
            result.Status == FixSequenceStatus.DuplicateOrOutOfOrder
        );

        Assert.Equal(1, acceptedCount);
        Assert.Equal(messageCount - 1, rejectedCount);
    }

    [Fact]
    public void Check_ReverseDirectionSessions_ShouldMaintainIndependentSequences()
    {
        var forwardFirst = _tracker.Check(CreateMessage(1, "SENDER-A", "SENDER-B"));

        var reverseFirst = _tracker.Check(CreateMessage(1, "SENDER-B", "SENDER-A"));

        var forwardSecond = _tracker.Check(CreateMessage(2, "SENDER-A", "SENDER-B"));

        var reverseSecond = _tracker.Check(CreateMessage(2, "SENDER-B", "SENDER-A"));

        Assert.Equal(FixSequenceStatus.Accepted, forwardFirst.Status);
        Assert.Equal(FixSequenceStatus.Accepted, reverseFirst.Status);
        Assert.Equal(FixSequenceStatus.Accepted, forwardSecond.Status);
        Assert.Equal(FixSequenceStatus.Accepted, reverseSecond.Status);
    }

    [Fact]
    public void Check_InvalidSequenceNumber_ShouldRejectZeroAndNegativeValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _tracker.Check(CreateMessage(0)));

        Assert.Throws<ArgumentOutOfRangeException>(() => _tracker.Check(CreateMessage(-1)));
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

    [Fact]
    public async Task Execute_SameSession_ShouldSerializeProcessing()
    {
        using var firstEntered = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();
        using var secondEntered = new ManualResetEventSlim();

        var firstTask = Task.Run(() => _tracker.Execute(CreateMessage(1), result =>
            {
                firstEntered.Set();

                if (!releaseFirst.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("First processing was not released.");
                }

                return result;
            }));

        Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(5)));

        var secondTask = Task.Run(() => _tracker.Execute(CreateMessage(2), result =>
            {
                secondEntered.Set();
                return result;
            }));

        var enteredBeforeRelease = secondEntered.Wait(TimeSpan.FromMilliseconds(200));

        releaseFirst.Set();

        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.False(enteredBeforeRelease);
        Assert.Equal(FixSequenceStatus.Accepted, results[0].Status);
        Assert.Equal(FixSequenceStatus.Accepted, results[1].Status);
    }

    [Fact]
    public async Task Execute_DifferentSessions_ShouldProcessIndependently()
    {
        using var firstEntered = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();

        var firstTask = Task.Run(() =>
            _tracker.Execute(CreateMessage(1, "SENDER-A", "TARGET"), result =>
            {
                firstEntered.Set();

                if (!releaseFirst.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("First processing was not released.");
                }

                return result;
            })
        );

        try
        {
            Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(5)));

            var secondTask = Task.Run(() =>
                _tracker.Execute(CreateMessage(1, "SENDER-B", "TARGET"), result => result)
            );

            var secondResult = await secondTask.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal(FixSequenceStatus.Accepted, secondResult.Status);
        }
        finally
        {
            releaseFirst.Set();
        }

        await firstTask;
    }

    [Fact]
    public void Execute_ProcessingFails_ShouldKeepSequenceConsumed()
    {
        Assert.Throws<InvalidOperationException>(() =>
            _tracker.Execute<FixSequenceCheckResult>(CreateMessage(1), _ =>
                throw new InvalidOperationException("Processing failed.")
            )
        );

        var retry = _tracker.Check(CreateMessage(1));

        Assert.Equal(FixSequenceStatus.DuplicateOrOutOfOrder, retry.Status);

        Assert.Equal(2, retry.ExpectedSequenceNumber);
    }
}
