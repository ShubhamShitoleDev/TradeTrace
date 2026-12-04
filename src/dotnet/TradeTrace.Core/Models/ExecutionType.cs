namespace TradeTrace.Core.Models;

public enum ExecutionType
{
    New,
    PartialFill,
    Fill,
    DoneForDay,
    Canceled,
    Replace,
    PendingCancel,
    Stopped,
    Rejected,
    Suspended,
    PendingNew,
    Calculated,
    Expired,
    Restated,
    PendingReplace,
    Trade,
    TradeCorrect,
    TradeCancel,
    OrderStatus,
}
