using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services.Diagnostics;

public class TelegramCallContextTests
{
    [Fact]
    public void DescribeInFlight_ListsEnteredOperationAndClearsOnExit()
    {
        // Arrange
        TelegramCallContext.Enter("GetPhotoBytes");
        try
        {
            TelegramCallContext.DescribeInFlight().Should().Contain("GetPhotoBytes");
        }
        finally
        {
            TelegramCallContext.Exit("GetPhotoBytes");
        }

        // Act
        var afterExit = TelegramCallContext.DescribeInFlight();

        // Assert
        (afterExit is null || !afterExit.Contains("GetPhotoBytes")).Should().BeTrue();
    }

    [Fact]
    public void DescribeInFlight_ShowsConcurrencyCount()
    {
        // Arrange
        TelegramCallContext.Enter("GetChatUsers");

        // Act
        TelegramCallContext.Enter("GetChatUsers");

        // Assert
        try
        {
            TelegramCallContext.DescribeInFlight().Should().Contain("GetChatUsers×2");
        }
        finally
        {
            TelegramCallContext.Exit("GetChatUsers");
            TelegramCallContext.Exit("GetChatUsers");
        }
    }
}
