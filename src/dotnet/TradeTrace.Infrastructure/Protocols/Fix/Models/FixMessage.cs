using System.Collections.ObjectModel;

namespace TradeTrace.Infrastructure.Protocols.Fix.Models;

/// <summary>
/// Represents a parsed FIX message.
/// Protocol parsing and validation will be handled
/// by the infrastructure layer later.
/// </summary>
public sealed class FixMessage
{
    public string BeginString { get; }

    public int BodyLength { get; }

    public string MessageType { get; }

    public int SequenceNumber { get; }

    public string SenderCompId { get; }

    public string TargetCompId { get; }

    public DateTimeOffset SendingTime { get; }

    public string CheckSum { get; }

    public IReadOnlyList<FixField> Fields { get; }

    public FixMessage(
        string beginString,
        int bodyLength,
        string messageType,
        int sequenceNumber,
        string senderCompId,
        string targetCompId,
        DateTimeOffset sendingTime,
        string checkSum,
        IEnumerable<FixField> fields
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(beginString);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageType);
        ArgumentException.ThrowIfNullOrWhiteSpace(senderCompId);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetCompId);
        ArgumentException.ThrowIfNullOrWhiteSpace(checkSum);
        ArgumentNullException.ThrowIfNull(fields);

        if (bodyLength < 0)
            throw new ArgumentOutOfRangeException(nameof(bodyLength));

        if (sequenceNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber));

        var fieldList = fields.ToList();

        if (fieldList.Any(field => field is null))
            throw new ArgumentException("Fields cannot contain null entries.");

        if (fieldList.Any(field => field.Tag <= 0))
            throw new ArgumentException("FIX tags must be positive.");

        if (fieldList.Any(field => field.Value is null))
            throw new ArgumentException("FIX field values cannot be null.");

        BeginString = beginString;
        BodyLength = bodyLength;
        MessageType = messageType;
        SequenceNumber = sequenceNumber;
        SenderCompId = senderCompId;
        TargetCompId = targetCompId;
        SendingTime = sendingTime;
        CheckSum = checkSum;

        Fields = new ReadOnlyCollection<FixField>(fieldList);
    }
}
