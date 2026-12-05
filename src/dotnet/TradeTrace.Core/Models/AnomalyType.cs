namespace TradeTrace.Core.Models;

public enum AnomalyType
{
    OrderRejected,
    MissingAcknowledgement,
    OrderStuckInPending,
    UnexpectedFillQuantity,
    SequenceGap,
    OrderCancellationRejected,
    OrderModificationRejected
}
