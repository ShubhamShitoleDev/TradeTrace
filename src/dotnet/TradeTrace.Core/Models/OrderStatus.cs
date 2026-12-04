namespace TradeTrace.Core.Models;

public enum OrderStatus
{
    Unknown,
    PendingNew,
    New,
    PartiallyFilled,
    Filled,
    PendingCancel,
    Canceled,
    Rejected,
    Expired,
}
