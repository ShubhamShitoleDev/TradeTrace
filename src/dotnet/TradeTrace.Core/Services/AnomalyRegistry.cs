using System.Collections.Concurrent;
using TradeTrace.Core.Models;

namespace TradeTrace.Core.Services;

public sealed class AnomalyRegistry
{
    private readonly ConcurrentDictionary<string, DetectedAnomaly> _activeAnomalies = new();

    public IReadOnlyList<DetectedAnomaly> Register(IEnumerable<DetectedAnomaly> anomalies)
    {
        ArgumentNullException.ThrowIfNull(anomalies);

        var newlyRegistered = new List<DetectedAnomaly>();

        foreach (var anomaly in anomalies)
        {
            ArgumentNullException.ThrowIfNull(anomaly);

            var key = CreateKey(anomaly.OrderId, anomaly.Type);

            if (_activeAnomalies.TryAdd(key, anomaly))
            {
                newlyRegistered.Add(anomaly);
            }
        }

        return newlyRegistered;
    }

    public IReadOnlyList<DetectedAnomaly> GetActive()
    {
        return _activeAnomalies.Values.OrderBy(x => x.DetectedAt).ToList();
    }

    public bool Resolve(string orderId, AnomalyType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderId);

        var key = CreateKey(orderId, type);

        return _activeAnomalies.TryRemove(key, out _);
    }

    private static string CreateKey(string orderId, AnomalyType type)
    {
        return $"{orderId}:{type}";
    }
}
