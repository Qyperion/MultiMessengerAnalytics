using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;

using System.Runtime.InteropServices;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram;

public class WTelegramClientConfigTests
{
    [Fact]
    public void Create_DeviceFields_NameTheSessionAfterTheApp()
    {
        // Arrange
        var config = WTelegramClientConfig.Create(new ApiCredentials(12345, "hash"));

        // Act & Assert
        config("device_model").Should().Be("MultiMessenger Analytics");
        config("system_version").Should().Be(RuntimeInformation.OSDescription);
        config("app_version").Should().NotBeNullOrWhiteSpace().And.NotContain("+");
    }

    [Fact]
    public void Create_Credentials_PassThroughAndAcceptAnyResumedUser()
    {
        // Arrange
        var config = WTelegramClientConfig.Create(new ApiCredentials(12345, "hash"));

        // Act & Assert
        config("api_id").Should().Be("12345");
        config("api_hash").Should().Be("hash");
        config("user_id").Should().Be("-1");
    }

    [Theory]
    [InlineData("phone_number")]
    [InlineData("verification_code")]
    [InlineData("lang_code")]
    [InlineData("server_address")]
    public void Create_OtherFields_AreLeftToWTelegramOrTheSignInSteps(string field)
    {
        // Arrange
        var config = WTelegramClientConfig.Create(new ApiCredentials(12345, "hash"));

        // Act & Assert
        config(field).Should().BeNull();
    }
}
