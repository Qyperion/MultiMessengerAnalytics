using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public sealed class BotUsageStatisticsTests
{
    private int _nextId;

    private Message Plain(string text = "hello") => new()
    {
        MessageId = $"m{++_nextId}",
        FromId = "u1",
        Date = new DateTime(2024, 3, 1, 9, 0, 0).AddMinutes(_nextId),
        Text = text,
    };

    private Message Through(string botId, string botName = "")
    {
        var message = Plain("sent");
        message.ViaBotId = botId;
        message.ViaBotName = botName;
        return message;
    }

    private Message Typed(string text, int offset, int length, bool forwarded = false)
    {
        var message = Plain(text);
        message.IsForwarded = forwarded;
        message.Entities = [new TextEntity { Type = TextEntityType.BotCommand, Offset = offset, Length = length }];
        return message;
    }

    [Fact]
    public void NoMessages_HaveNoBotsNoCommandsAndNoShare()
    {
        // Act
        var usage = new BotUsageStatistics([]);

        // Assert
        usage.ViaBotCount.Should().Be(0);
        usage.ViaBotShare.Should().BeNull();
        usage.Bots.Should().BeEmpty();
        usage.Commands.Should().BeEmpty();
        usage.CommandsCount.Should().Be(0);
    }

    [Fact]
    public void MessagesThroughABot_AreCountedByBot_TheMostUsedFirst()
    {
        // Arrange
        Message[] messages = [Through("20", "@vote"), Through("10", "@gif"), Through("10", "@gif"), Plain()];

        // Act
        var usage = new BotUsageStatistics(messages);

        // Assert
        usage.ViaBotCount.Should().Be(3);
        usage.ViaBotShare.Should().Be(0.75);
        usage.Bots.Should().Equal(new BotUse("10", "@gif", 2), new BotUse("20", "@vote", 1));
        usage.MessagesThrough("10").Should().Be(2);
        usage.MessagesThrough("404").Should().Be(0);
    }

    [Fact]
    public void AForwardOfAMessageThroughABot_IsNotTheForwardersOwn()
    {
        // Arrange
        var receipt = Through("20", "@receipts");
        receipt.IsForwarded = true;

        // Act
        var usage = new BotUsageStatistics([receipt, Through("10", "@gif")]);

        // Assert
        usage.ViaBotCount.Should().Be(1);
        usage.ViaBotShare.Should().Be(0.5);
        usage.Bots.Should().Equal(new BotUse("10", "@gif", 1));
    }

    [Fact]
    public void ABot_TakesTheNameOfTheLatestMessageThatGaveOne_AndItsIdWhenNoneDid()
    {
        // Arrange
        Message[] messages = [Through("10", "@old_name"), Through("10", "@new_name"), Through("10"), Through("30")];

        // Act
        var usage = new BotUsageStatistics(messages);

        // Assert
        usage.Bots.Should().Equal(new BotUse("10", "@new_name", 3), new BotUse("30", "30", 1));
    }

    [Fact]
    public void Commands_AreReadFromTheMarkedSpan_InLowerCase_WithoutTheBotTheyAddress()
    {
        // Arrange
        Message[] messages =
        [
            Typed("/Start", 0, 6),
            Typed("/start@some_bot now", 0, 15),
            Typed("please /help", 7, 5),
            Typed("/start", 0, 6, forwarded: true),
            Typed("/broken", 3, 40),
        ];

        // Act
        var usage = new BotUsageStatistics(messages);

        // Assert
        usage.Commands.Should().Equal(new CommandUse("/start", 2), new CommandUse("/help", 1));
        usage.CommandsCount.Should().Be(3);
        usage.UsesOf("/start").Should().Be(2);
        usage.UsesOf("/stop").Should().Be(0);
    }
}
