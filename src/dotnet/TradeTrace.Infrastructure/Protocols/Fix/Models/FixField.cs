
namespace TradeTrace.Infrastructure.Protocols.Fix.Models;

/// <summary>
/// Represents one FIX tag-value pair.
/// A list of these preserves the original field order
/// and supports repeating tags.
/// </summary>
public sealed record FixField(int Tag, string Value);
