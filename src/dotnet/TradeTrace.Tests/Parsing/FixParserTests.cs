using TradeTrace.Infrastructure.Parsing;

namespace TradeTrace.Tests.Parsing;

public class FixParserTests
{
    private readonly FixParser _parser = new();

    [Fact]
    public void Parse_ValidMessage_ShouldReturnSuccess()
    {
        // Arrange
        var rawMessage = FixMessageBuilder.Build(
            "35=D",
            "34=1",
            "49=SENDER",
            "56=TARGET",
            "52=20261129-10:00:00"
        );

        // Act
        var result = _parser.Parse(rawMessage);

        // Assert
        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.Message);

        Assert.Equal("FIX.4.4", result.Message.BeginString);
        Assert.Equal("D", result.Message.MessageType);
        Assert.Equal(1, result.Message.SequenceNumber);
        Assert.Equal("SENDER", result.Message.SenderCompId);
    }

    [Fact]
    public void Parse_EmptyMessage_ShouldReturnFailure()
    {
        // Act
        var result = _parser.Parse("");

        // Assert
        Assert.False(result.Success);
        Assert.Null(result.Message);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void Parse_MissingChecksum_ShouldReturnFailure()
    {
        var rawMessage =
            "8=FIX.4.4\u0001"
            + "9=100\u0001"
            + "35=D\u0001"
            + "34=1\u0001"
            + "49=SENDER\u0001"
            + "56=TARGET\u0001"
            + "52=20261129-10:00:00\u0001";

        var result = _parser.Parse(rawMessage);

        Assert.False(result.Success);
        Assert.Null(result.Message);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void Parse_InvalidBodyLength_ShouldReturnFailure()
    {
        // Arrange
        var validMessage = FixMessageBuilder.Build(
            "35=D",
            "34=1",
            "49=SENDER",
            "56=TARGET",
            "52=20261129-10:00:00"
        );

        // Change the BodyLength value without changing the body.
        var invalidMessage = validMessage.Replace("9=", "9=999", StringComparison.Ordinal);

        // Act
        var result = _parser.Parse(invalidMessage);

        // Assert
        Assert.False(result.Success);
        Assert.Null(result.Message);
        Assert.Contains("BodyLength", result.Error);
    }

    [Fact]
    public void Parse_InvalidChecksum_ShouldReturnFailure()
    {
        // Arrange
        var validMessage = FixMessageBuilder.Build(
            "35=D",
            "34=1",
            "49=SENDER",
            "56=TARGET",
            "52=20261129-10:00:00"
        );

        var checksumStart = validMessage.LastIndexOf("\u000110=", StringComparison.Ordinal) + 1;

        var originalChecksum = validMessage.Substring(checksumStart + 3, 3);

        var wrongChecksum = originalChecksum == "000" ? "001" : "000";

        var invalidMessage = validMessage[..(checksumStart + 3)] + wrongChecksum + "\u0001";

        // Act
        var result = _parser.Parse(invalidMessage);

        // Assert
        Assert.False(result.Success);
        Assert.Null(result.Message);
        Assert.Contains("CheckSum", result.Error);
    }

    [Fact]
    public void Parse_InvalidSendingTime_ShouldReturnFailure()
    {
        // Arrange
        var rawMessage = FixMessageBuilder.Build(
            "35=D",
            "34=1",
            "49=SENDER",
            "56=TARGET",
            "52=INVALID_TIMESTAMP"
        );

        // Act
        var result = _parser.Parse(rawMessage);

        // Assert
        Assert.False(result.Success);
        Assert.Null(result.Message);
        Assert.Contains("required header fields", result.Error);
    }
}
