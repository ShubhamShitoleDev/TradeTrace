namespace TradeTrace.Core.Services;

public sealed class AnomalyDetectionOptions
{
    public TimeSpan AcknowledgementTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan CancellationTimeout { get; init; } = TimeSpan.FromSeconds(15);
}
