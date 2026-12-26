using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class DialogAnalysisContextTests
{
    private static readonly DateTime Second = new(2026, 1, 10, 12, 0, 0);

    [Fact]
    public void Build_OrdersTheMessagesAsTheyWereSent_ThoughTheyComeNewestFirst()
    {
        // Arrange — a command and the bot's answer within one second, then the next command.
        List<Message> newestFirst =
        [
            new() { MessageId = "12", FromId = "u1", Date = Second.AddMinutes(1), Text = "/next" },
            new() { MessageId = "11", FromId = "u2", Date = Second, Text = "Done" },
            new() { MessageId = "10", FromId = "u1", Date = Second, Text = "/start" },
        ];

        // Act
        var context = DialogAnalysisContext.Build(newestFirst, TestUsers.AliceAndBob(), new StatisticsConfiguration());

        // Assert
        context.OrderedMessages.Select(message => message.MessageId).Should().Equal("10", "11", "12");
        context.Facts.Select(facts => facts.Message.MessageId).Should().Equal("10", "11", "12");
    }
}
