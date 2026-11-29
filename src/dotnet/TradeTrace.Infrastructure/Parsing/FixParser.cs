
using System.Globalization;
using System.Text;
using TradeTrace.Infrastructure.Protocols.Fix.Models;

namespace TradeTrace.Infrastructure.Parsing;

public sealed class FixParser
{
    private const char Soh = '\u0001';

    public FixParseResult Parse(string rawMessage)
    {
        if (string.IsNullOrWhiteSpace(rawMessage))
            return FixParseResult.Fail("Message is empty.");

        // This initial parser supports ASCII FIX messages.
        if (rawMessage.Any(character => character > 127))
            return FixParseResult.Fail(
                "Non-ASCII characters are not supported.");

        // A FIX message must end with exactly one SOH delimiter.
        if (!rawMessage.EndsWith(Soh))
            return FixParseResult.Fail(
                "FIX message must end with SOH delimiter.");

        var normalized = rawMessage[..^1];
        var tokens = normalized.Split(Soh);

        if (tokens.Any(string.IsNullOrEmpty))
            return FixParseResult.Fail(
                "FIX message contains an empty field.");

        var fields = new List<FixField>();

        foreach (var token in tokens)
        {
            var separator = token.IndexOf('=');

            if (separator <= 0)
                return FixParseResult.Fail(
                    $"Invalid FIX field: {token}");

            var tagText = token[..separator];
            var value = token[(separator + 1)..];

            if (!int.TryParse(
                tagText,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var tag) || tag <= 0)
            {
                return FixParseResult.Fail(
                    $"Invalid FIX tag: {tagText}");
            }

            fields.Add(new FixField(tag, value));
        }

        // Validate minimum structure and header ordering.
        if (fields.Count < 8)
            return FixParseResult.Fail(
                "Insufficient FIX fields.");

        if (fields[0].Tag != 8 ||
            fields[1].Tag != 9 ||
            fields[2].Tag != 35)
        {
            return FixParseResult.Fail(
                "Invalid FIX header ordering.");
        }

        if (fields[^1].Tag != 10)
            return FixParseResult.Fail(
                "Checksum field is missing or not last.");

        if (fields.Count(field => field.Tag == 8) != 1 ||
            fields.Count(field => field.Tag == 9) != 1 ||
            fields.Count(field => field.Tag == 35) != 1 ||
            fields.Count(field => field.Tag == 10) != 1)
        {
            return FixParseResult.Fail(
                "Duplicate FIX framing or header field.");
        }

        var beginString = fields[0].Value;

        if (beginString != "FIX.4.4")
            return FixParseResult.Fail(
                "Unsupported FIX version.");

        // Validate BodyLength (tag 9).
        if (!int.TryParse(
            fields[1].Value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var bodyLength) || bodyLength < 0)
        {
            return FixParseResult.Fail(
                "Invalid BodyLength.");
        }

        var firstSoh = rawMessage.IndexOf(Soh);
        var secondSoh = rawMessage.IndexOf(Soh, firstSoh + 1);

        if (secondSoh < 0)
            return FixParseResult.Fail(
                "FIX header is incomplete.");

        var bodyStart = secondSoh + 1;

        // Locate the beginning of tag 10.
        var checksumMarker = $"{Soh}10=";
        var markerIndex = rawMessage.LastIndexOf(
            checksumMarker,
            StringComparison.Ordinal);

        if (markerIndex < 0)
            return FixParseResult.Fail(
                "Checksum field is missing.");

        var checksumStart = markerIndex + 1;

        var actualBodyLength = Encoding.ASCII.GetByteCount(
            rawMessage.Substring(
                bodyStart,
                checksumStart - bodyStart));

        if (actualBodyLength != bodyLength)
            return FixParseResult.Fail(
                $"BodyLength mismatch. Expected {bodyLength}, actual {actualBodyLength}.");

        // Validate CheckSum (tag 10).
        var checksumText = fields[^1].Value;

        if (checksumText.Length != 3 ||
            !int.TryParse(
                checksumText,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var suppliedChecksum) ||
            suppliedChecksum > 255)
        {
            return FixParseResult.Fail(
                "Invalid CheckSum. It must be a three-digit value from 000 to 255.");
        }

        var checksumBytes = Encoding.ASCII.GetBytes(
            rawMessage[..checksumStart]);

        var calculatedChecksum =
            checksumBytes.Sum(value => (int)value) % 256;

        if (calculatedChecksum != suppliedChecksum)
            return FixParseResult.Fail(
                $"CheckSum mismatch. Expected {calculatedChecksum:D3}, received {suppliedChecksum:D3}.");

        // Validate required application header fields.
        var messageType = fields[2].Value;
        var sequence = GetRequiredInt(fields, 34);
        var sender = GetRequiredString(fields, 49);
        var target = GetRequiredString(fields, 56);
        var sendingTime = GetRequiredTime(fields, 52);

        if (string.IsNullOrWhiteSpace(messageType) ||
            sequence is null ||
            sender is null ||
            target is null ||
            sendingTime is null)
        {
            return FixParseResult.Fail(
                "One or more required header fields are missing or invalid.");
        }

        var message = new FixMessage(
            beginString,
            bodyLength,
            messageType,
            sequence.Value,
            sender,
            target,
            sendingTime.Value,
            checksumText,
            fields.Skip(3).Take(fields.Count - 4));

        return FixParseResult.Ok(message);
    }

    private static int? GetRequiredInt(
        List<FixField> fields,
        int tag)
    {
        var value = GetRequiredString(fields, tag);

        return int.TryParse(
            value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var result) && result > 0
                ? result
                : null;
    }

    private static string? GetRequiredString(
        List<FixField> fields,
        int tag)
    {
        var matches = fields
            .Where(field => field.Tag == tag)
            .ToList();

        return matches.Count == 1 &&
               !string.IsNullOrWhiteSpace(matches[0].Value)
            ? matches[0].Value
            : null;
    }

    private static DateTimeOffset? GetRequiredTime(
        List<FixField> fields,
        int tag)
    {
        var value = GetRequiredString(fields, tag);

        if (!DateTime.TryParseExact(
            value,
            "yyyyMMdd-HH:mm:ss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var result))
        {
            return null;
        }

        return new DateTimeOffset(
            DateTime.SpecifyKind(result, DateTimeKind.Utc));
    }
}
