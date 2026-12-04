using TradeTrace.Infrastructure.Protocols.Fix.Models;

namespace TradeTrace.Tests;

public class FixMessageTests
{
    [Fact]
    public void Constructor_ShouldCreateValidFixMessage()
    {
        // Arrange
        var fields = new List<FixField>
        {
            new(11, "ORD001"),
            new(55, "NIFTY"),
            new(54, "1"),
            new(38, "100"),
        };

        var sendingTime = DateTimeOffset.UtcNow;

        // Act
        var message = new FixMessage(
            beginString: "FIX.4.4",
            bodyLength: 100,
            messageType: "D",
            sequenceNumber: 1,
            senderCompId: "STRATEGY01",
            targetCompId: "EXCHANGE01",
            sendingTime: sendingTime,
            checkSum: "123",
            fields: fields
        );

        // Assert
        Assert.Equal("FIX.4.4", message.BeginString);
        Assert.Equal("D", message.MessageType);
        Assert.Equal(1, message.SequenceNumber);
        Assert.Equal("ORD001", message.Fields[0].Value);
        Assert.Equal(4, message.Fields.Count);
    }

    [Fact]
    public void Constructor_ShouldRejectInvalidSequenceNumber()
    {
        // Arrange
        var fields = new List<FixField>();

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FixMessage(
                "FIX.4.4",
                100,
                "D",
                0,
                "STRATEGY01",
                "EXCHANGE01",
                DateTimeOffset.UtcNow,
                "123",
                fields
            )
        );
    }
}
