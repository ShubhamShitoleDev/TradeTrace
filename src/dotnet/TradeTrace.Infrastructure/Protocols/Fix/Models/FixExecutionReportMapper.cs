
using System.Globalization;
using TradeTrace.Core.Models;
using TradeTrace.Infrastructure.Protocols.Fix.Models;

namespace TradeTrace.Infrastructure.Protocols.Fix.Mapping;

public sealed class FixExecutionReportMapper
{
    public FixMappingResult Map(FixMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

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

        if (!TryReadField(message, 150, true, out var executionTypeValue, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 14, true, out var cumQtyValue, out error))
            return FixMappingResult.Fail(error!);

        // Optional fields
        if (!TryReadField(message, 6, false, out var avgPxValue, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 19, false, out var execRefId, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 32, false, out var lastQtyValue, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 31, false, out var lastPxValue, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 60, false, out var transactTimeValue, out error))
            return FixMappingResult.Fail(error!);

        if (!TryReadField(message, 58, false, out var reason, out error))
            return FixMappingResult.Fail(error!);

        if (!TryMapStatus(statusValue!, out var status))
        {
            return FixMappingResult.Fail(
                $"Unsupported FIX OrdStatus (tag 39): {statusValue}");
        }

        if (!TryMapExecutionType(executionTypeValue!, out var executionType))
        {
            return FixMappingResult.Fail(
                $"Unsupported FIX ExecType (tag 150): {executionTypeValue}");
        }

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

        decimal? averageFillPrice = null;

        if (cumulativeFilledQuantity > 0)
        {
            if (string.IsNullOrWhiteSpace(avgPxValue)
                || !TryParseDecimal(avgPxValue, out var parsedAvgPrice)
                || parsedAvgPrice <= 0)
            {
                return FixMappingResult.Fail(
                    "A valid positive average price (tag 6) is required when cumulative quantity is positive.");
            }

            averageFillPrice = parsedAvgPrice;
        }

        // ExecRefID is required for Trade Correct and Trade Cancel.
        if (executionType is ExecutionType.TradeCorrect
            or ExecutionType.TradeCancel)
        {
            if (string.IsNullOrWhiteSpace(execRefId))
            {
                return FixMappingResult.Fail(
                    "ExecRefID (tag 19) is required for Trade Correct and Trade Cancel.");
            }
        }

        // LastQty and LastPx must either both be present or both be absent.
        if ((lastQtyValue is null) != (lastPxValue is null))
        {
            return FixMappingResult.Fail(
                "FIX tags 32 (LastQty) and 31 (LastPx) must be provided together.");
        }

        decimal? lastQuantity = null;
        decimal? lastPrice = null;

        if (lastQtyValue is not null && lastPxValue is not null)
        {
            if (!TryParseDecimal(lastQtyValue, out var parsedLastQty)
                || parsedLastQty <= 0)
            {
                return FixMappingResult.Fail(
                    "Invalid LastQty (tag 32). Expected a positive quantity.");
            }

            if (!TryParseDecimal(lastPxValue, out var parsedLastPx)
                || parsedLastPx <= 0)
            {
                return FixMappingResult.Fail(
                    "Invalid LastPx (tag 31). Expected a positive price.");
            }

            lastQuantity = parsedLastQty;
            lastPrice = parsedLastPx;
        }

        // Trade Correct requires the replacement execution details.
        if (executionType == ExecutionType.TradeCorrect
            && (lastQuantity is null || lastPrice is null))
        {
            return FixMappingResult.Fail(
                "LastQty (tag 32) and LastPx (tag 31) are required for Trade Correct.");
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
            reason,
            executionType,
            execRefId,
            lastQuantity,
            lastPrice);

        return FixMappingResult.Ok(orderEvent);
    }

    private static bool TryParseDecimal(
        string value,
        out decimal result)
    {
        return decimal.TryParse(
            value,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out result);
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

    private static bool TryMapExecutionType(
        string value,
        out ExecutionType executionType)
    {
        executionType = value switch
        {
            "0" => ExecutionType.New,
            "1" => ExecutionType.PartialFill,
            "2" => ExecutionType.Fill,
            "3" => ExecutionType.DoneForDay,
            "4" => ExecutionType.Canceled,
            "5" => ExecutionType.Replace,
            "6" => ExecutionType.PendingCancel,
            "7" => ExecutionType.Stopped,
            "8" => ExecutionType.Rejected,
            "9" => ExecutionType.Suspended,
            "A" => ExecutionType.PendingNew,
            "B" => ExecutionType.Calculated,
            "C" => ExecutionType.Expired,
            "D" => ExecutionType.Restated,
            "E" => ExecutionType.PendingReplace,
            "F" => ExecutionType.Trade,
            "G" => ExecutionType.TradeCorrect,
            "H" => ExecutionType.TradeCancel,
            "I" => ExecutionType.OrderStatus,
            _ => (ExecutionType)(-1)
        };

        return (int)executionType != -1;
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
