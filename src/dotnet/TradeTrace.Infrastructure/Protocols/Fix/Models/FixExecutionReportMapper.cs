using System.Globalization;
using TradeTrace.Core.Models;
using TradeTrace.Infrastructure.Protocols.Fix.Models;

namespace TradeTrace.Infrastructure.Protocols.Fix.Mapping;

public sealed class FixExecutionReportMapper
{
    public FixMappingResult Map(FixMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        // Only Execution Reports (35=8) are supported.
        if (message.MessageType != "8")
        {
            return FixMappingResult.Fail(
                "Unsupported FIX message type. Expected 35=8.");
        }

        // Required fields
        if (!TryReadField(message, 17, true, out var execId, out var error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 37, true, out var orderId, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 39, true, out var statusValue, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 14, true, out var cumQtyValue, out error))
            return FixMappingResult.Fail(error!);

        // Optional fields
        if (!TryReadField(message, 6, false, out var avgPxValue, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 60, false, out var transactTimeValue, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 58, false, out var reason, out error))
            return FixMappingResult.Fail(error!);

        // Parse order status
        if (!TryMapStatus(statusValue!, out var status))
        {
            return FixMappingResult.Fail(
                $"Unsupported FIX OrdStatus (tag 39): {statusValue}");
        }

        // Parse cumulative filled quantity
        if (!decimal.TryParse(
                cumQtyValue,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var cumulativeFilledQuantity)
            || cumulativeFilledQuantity < 0)
        {
            return FixMappingResult.Fail(
                "Invalid cumulative filled quantity (tag 14).");
        }

        // Parse average fill price
        decimal? averageFillPrice = null;

        if (cumulativeFilledQuantity > 0)
        {
            if (string.IsNullOrWhiteSpace(avgPxValue)
                || !decimal.TryParse(
                    avgPxValue,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var parsedAvgPrice)
                || parsedAvgPrice <= 0)
            {
                return FixMappingResult.Fail(
                    "A valid positive average price (tag 6) is required when cumulative quantity is positive.");
            }

            averageFillPrice = parsedAvgPrice;
        }

        // Tag 60 = TransactTime.
        // If missing, use tag 52 = SendingTime.
        var occurredAt = message.SendingTime;

        if (transactTimeValue is not null)
        {
            if (!TryParseFixTimestamp(transactTimeValue, out occurredAt))
            {
                return FixMappingResult.Fail(
                    "Invalid transaction time (tag 60).");
            }
        }

        var orderEvent = new OrderEvent(
            execId!,
            orderId!,
            status,
            occurredAt,
            cumulativeFilledQuantity,
            averageFillPrice,
            reason);

        return FixMappingResult.Ok(orderEvent);
    }

    private static bool TryMapStatus(
        string value,
        out OrderStatus status)
    {
        status = value switch
        {
            "0" => OrderStatus.New,
            "1" => OrderStatus.PartiallyFilled,
            "2" => OrderStatus.Filled,
            "4" => OrderStatus.Canceled,
            "6" => OrderStatus.PendingCancel,
            "8" => OrderStatus.Rejected,
            "A" => OrderStatus.PendingNew,
            "C" => OrderStatus.Expired,
            _ => OrderStatus.Unknown
        };

        return status != OrderStatus.Unknown;
    }

    private static bool TryReadField(
        FixMessage message,
        int tag,
        bool required,
        out string? value,
        out string? error)
    {
        var matchingFields = message.Fields
            .Where(field => field.Tag == tag)
            .ToList();

        value = null;
        error = null;

        if (matchingFields.Count > 1)
        {
            error = $"Duplicate FIX tag detected: {tag}.";
            return false;
        }

        if (matchingFields.Count == 0)
        {
            if (required)
            {
                error = $"Required FIX tag is missing: {tag}.";
                return false;
            }

            return true;
        }

        value = matchingFields[0].Value;

        if (string.IsNullOrWhiteSpace(value))
        {
            error = $"FIX tag {tag} cannot be empty.";
            return false;
        }

        return true;
    }

    private static bool TryParseFixTimestamp(
        string value,
        out DateTimeOffset timestamp)
    {
        string[] formats =
        [
            "yyyyMMdd-HH:mm:ss",
            "yyyyMMdd-HH:mm:ss.FFFFFFF"
        ];

        return DateTimeOffset.TryParseExact(
            value,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal |
            DateTimeStyles.AdjustToUniversal,
            out timestamp);
    }
}