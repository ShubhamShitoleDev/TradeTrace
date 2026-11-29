
using System.Text;

namespace TradeTrace.Tests.Parsing;

public static class FixMessageBuilder
{
    private const char Soh = '\u0001';

    public static string Build(params string[] bodyFields)
    {
        ArgumentNullException.ThrowIfNull(bodyFields);

        if (bodyFields.Length == 0)
            throw new ArgumentException("Body fields are required.");

        foreach (var field in bodyFields)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(field);

            if (field.Contains(Soh))
                throw new ArgumentException(
                    "Fields must not contain SOH delimiters.");
        }

        // Build the message body. Every field ends with SOH.
        var body = string.Join(Soh, bodyFields) + Soh;

        // FIX BodyLength counts bytes after tag 9's SOH,
        // up to (but not including) the "10=" field.
        var bodyLength = Encoding.ASCII.GetByteCount(body);

        var header =
            $"8=FIX.4.4{Soh}" +
            $"9={bodyLength}{Soh}";

        // CheckSum covers everything from tag 8
        // through the SOH immediately before tag 10.
        var messageWithoutChecksum = header + body;

        var bytes = Encoding.ASCII.GetBytes(messageWithoutChecksum);

        var checksum = bytes.Sum(b => (int)b) % 256;

        return messageWithoutChecksum +
               $"10={checksum:D3}{Soh}";
    }
}
