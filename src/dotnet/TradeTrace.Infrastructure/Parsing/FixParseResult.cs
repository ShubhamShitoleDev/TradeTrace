using TradeTrace.Infrastructure.Protocols.Fix.Models;

namespace TradeTrace.Infrastructure.Parsing;

public sealed record FixParseResult(
    bool Success,
    FixMessage? Message,
    string? Error)
{
    public static FixParseResult Ok(FixMessage message)
        => new(true, message, null);

    public static FixParseResult Fail(string error)
        => new(false, null, error);
}
