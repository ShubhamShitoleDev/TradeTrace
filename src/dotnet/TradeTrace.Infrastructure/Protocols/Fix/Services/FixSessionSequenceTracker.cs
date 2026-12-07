using System.Collections.Concurrent;
using TradeTrace.Infrastructure.Protocols.Fix.Models;

namespace TradeTrace.Infrastructure.Protocols.Fix.Services;

public enum FixSequenceStatus
{
    Accepted,
    GapDetected,
    DuplicateOrOutOfOrder,
}

public sealed record FixSequenceCheckResult(
    FixSequenceStatus Status,
    int ExpectedSequenceNumber,
    int ReceivedSequenceNumber,
    int? MissingFrom,
    int? MissingTo
)
{
    public bool IsAccepted => Status == FixSequenceStatus.Accepted;
}

public sealed class FixSessionSequenceTracker
{
    private readonly ConcurrentDictionary<SessionKey, SessionState> _sessions = new();

    public FixSequenceCheckResult Check(FixMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var session = GetSession(message);

        lock (session.SyncRoot)
        {
            return CheckUnderLock(message, session);
        }
    }

    public T Execute<T>(FixMessage message, Func<FixSequenceCheckResult, T> processor)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(processor);

        var session = GetSession(message);

        lock (session.SyncRoot)
        {
            var sequenceResult = CheckUnderLock(message, session);

            return processor(sequenceResult);
        }
    }

    private SessionState GetSession(FixMessage message)
    {
        if (message.SequenceNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(message.SequenceNumber),
                message.SequenceNumber,
                "FIX sequence number must be greater than zero."
            );
        }

        var key = new SessionKey(message.SenderCompId, message.TargetCompId);

        return _sessions.GetOrAdd(key, _ => new SessionState());
    }

    private static FixSequenceCheckResult CheckUnderLock(FixMessage message, SessionState session)
    {
        var expected = session.NextExpectedSequenceNumber;
        var received = message.SequenceNumber;

        if (received == expected)
        {
            session.NextExpectedSequenceNumber++;

            return new FixSequenceCheckResult(
                FixSequenceStatus.Accepted,
                expected,
                received,
                null,
                null
            );
        }

        if (received > expected)
        {
            return new FixSequenceCheckResult(
                FixSequenceStatus.GapDetected,
                expected,
                received,
                expected,
                received - 1
            );
        }

        return new FixSequenceCheckResult(
            FixSequenceStatus.DuplicateOrOutOfOrder,
            expected,
            received,
            null,
            null
        );
    }

    private readonly record struct SessionKey(string SenderCompId, string TargetCompId);

    private sealed class SessionState
    {
        public object SyncRoot { get; } = new();

        public int NextExpectedSequenceNumber { get; set; } = 1;
    }
}
