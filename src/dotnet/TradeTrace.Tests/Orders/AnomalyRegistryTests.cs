using TradeTrace.Core.Models;
using TradeTrace.Core.Services;
using Xunit;

namespace TradeTrace.Tests.Orders;

public class AnomalyRegistryTests
{
    private static DetectedAnomaly CreateAnomaly(string orderId, AnomalyType type)
    {
        return new DetectedAnomaly(
            Guid.NewGuid().ToString("N"),
            orderId,
            type,
            "High",
            "Test anomaly",
            DateTimeOffset.UtcNow,
            null
        );
    }

    [Fact]
    public void Register_FirstAnomaly_ShouldRegisterSuccessfully()
    {
        var registry = new AnomalyRegistry();
        var anomaly = CreateAnomaly("ORDER-001", AnomalyType.OrderRejected);

        var result = registry.Register(new[] { anomaly });

        Assert.Single(result);
        Assert.Single(registry.GetActive());
    }

    [Fact]
    public void Register_DuplicateAnomaly_ShouldIgnoreDuplicate()
    {
        var registry = new AnomalyRegistry();
        var anomaly = CreateAnomaly("ORDER-001", AnomalyType.OrderRejected);

        registry.Register(new[] { anomaly });

        var result = registry.Register(new[] { anomaly });

        Assert.Empty(result);
        Assert.Single(registry.GetActive());
    }

    [Fact]
    public void Register_DifferentAnomalyType_ShouldRegister()
    {
        var registry = new AnomalyRegistry();

        var rejected = CreateAnomaly("ORDER-001", AnomalyType.OrderRejected);

        var missingAck = CreateAnomaly("ORDER-001", AnomalyType.MissingAcknowledgement);

        registry.Register(new[] { rejected });

        var result = registry.Register(new[] { missingAck });

        Assert.Single(result);
        Assert.Equal(2, registry.GetActive().Count);
    }

    [Fact]
    public void Resolve_ThenRegister_ShouldAllowNewAnomaly()
    {
        var registry = new AnomalyRegistry();
        var anomaly = CreateAnomaly("ORDER-001", AnomalyType.OrderRejected);

        registry.Register(new[] { anomaly });

        var resolved = registry.Resolve("ORDER-001", AnomalyType.OrderRejected);

        var result = registry.Register(
            new[] { CreateAnomaly("ORDER-001", AnomalyType.OrderRejected) }
        );

        Assert.True(resolved);
        Assert.Single(result);
        Assert.Single(registry.GetActive());
    }
}
