using TradeTrace.Core.Models;

namespace TradeTrace.Infrastructure.Protocols.Fix.Mapping;

public sealed record FixMappingResult(
    bool Success,
    OrderEvent? OrderEvent,
    string? Error)
{
    public static FixMappingResult Ok(OrderEvent orderEvent)
        => new(true, orderEvent, null);

    public static FixMappingResult Fail(string error)
        => new(false, null, error);
}