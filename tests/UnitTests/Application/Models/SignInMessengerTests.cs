using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class SignInMessengerTests
{
    private static Way Account(string messenger, string? logo = "logo") => new($"{messenger} account", messenger, logo, AcceptsOwnApiCredentials: true);

    private static Way Import(string messenger, string? logo = null) => new($"{messenger} import", messenger, logo, AcceptsOwnApiCredentials: false);

    [Fact]
    public void Of_GathersTheWaysOfAMessenger_InTheOrderTheProvidersComeIn()
    {
        // Arrange
        var telegramAccount = Account("Telegram");
        var instagramImport = Import("Instagram", "instagram logo");
        var telegramImport = Import("Telegram");

        // Act
        var messengers = SignInMessenger.Of([telegramAccount, instagramImport, telegramImport]);

        // Assert
        messengers.Select(messenger => messenger.Name).Should().Equal("Telegram", "Instagram");
        messengers[0].Ways.Should().Equal(telegramAccount, telegramImport);
        messengers[1].Ways.Should().Equal(instagramImport);
    }

    [Fact]
    public void Of_TakesTheLogoFromTheFirstWayThatHasOne()
    {
        // Act
        var messenger = SignInMessenger.Of([Import("Telegram"), Account("Telegram", "telegram logo")]).Single();

        // Assert
        messenger.LogoSrc.Should().Be("telegram logo");
    }

    [Fact]
    public void Of_AMessengerWhoseWaysHaveNoPicture_HasNoLogo()
    {
        // Act & Assert
        SignInMessenger.Of([Import("Telegram")]).Single().LogoSrc.Should().BeNull();
    }

    [Fact]
    public void DirectWay_OfTheOnlyWayWithNothingToFillIn_IsThatWay()
    {
        // Arrange
        var import = Import("Instagram");

        // Act & Assert
        SignInMessenger.Of([import]).Single().DirectWay.Should().Be(import);
    }

    [Fact]
    public void DirectWay_OfAWayThatTakesOwnApiCredentials_IsNone_SoTheirFieldsStayReachable()
    {
        // Act & Assert
        SignInMessenger.Of([Account("Telegram")]).Single().DirectWay.Should().BeNull();
    }

    [Fact]
    public void DirectWay_OfSeveralWays_IsNone()
    {
        // Act & Assert
        SignInMessenger.Of([Import("Telegram"), Import("Telegram") with { ProviderName = "Another" }]).Single().DirectWay.Should().BeNull();
    }

    [Theory]
    [InlineData(true, false, "account")]
    [InlineData(false, true, "export file")]
    [InlineData(true, true, "account or export file")]
    public void ReadFrom_SaysWhatTheWaysInTake(bool hasAccount, bool hasImport, string expected)
    {
        // Arrange
        Way[] ways = [.. hasImport ? [Import("Telegram")] : Array.Empty<Way>(), .. hasAccount ? [Account("Telegram")] : Array.Empty<Way>()];

        // Act & Assert
        SignInMessenger.Of(ways).Single().ReadFrom.Should().Be(expected);
    }

    [Fact]
    public void TheTelegramExport_IsAWayIntoTelegram_AndTheOtherImportsAreMessengersOfTheirOwn()
    {
        // Act
        var messengers = SignInMessenger.Of(
        [
            new TelegramExportConversationProviderInfo(), new InstagramConversationProviderInfo(), new MessengerConversationProviderInfo(), new SignalConversationProviderInfo(),
            new WhatsAppConversationProviderInfo(),
        ]);

        // Assert
        messengers.Select(messenger => messenger.Name).Should().Equal("Telegram", "Instagram", "Facebook Messenger", "Signal", "WhatsApp");
        messengers[2].DirectWay.Should().BeOfType<MessengerConversationProviderInfo>("its one way in has nothing to fill in");
        messengers[3].DirectWay.Should().BeOfType<SignalConversationProviderInfo>("its one way in has nothing to fill in");
        messengers[4].DirectWay.Should().BeOfType<WhatsAppConversationProviderInfo>("its one way in has nothing to fill in");
    }

    [Fact]
    public void LogoOf_AnImport_IsTheLogoOfItsMessenger_TakenFromAnotherWayIn()
    {
        // Arrange
        var import = Import("Telegram");
        IConversationProviderInfo[] providers = [import, Account("Telegram", "telegram logo"), Import("Signal", "signal logo")];

        // Act & Assert
        SignInMessenger.LogoOf(providers, import.ProviderName).Should().Be("telegram logo");
        SignInMessenger.LogoOf(providers, "Signal import").Should().Be("signal logo");
    }

    [Fact]
    public void LogoOf_AProviderThatIsNotLoaded_OrAMessengerWithoutAPicture_IsNone()
    {
        // Arrange
        IConversationProviderInfo[] providers = [Import("Telegram")];

        // Act & Assert
        SignInMessenger.LogoOf(providers, "Telegram import").Should().BeNull();
        SignInMessenger.LogoOf(providers, "Gone").Should().BeNull();
    }

    [Fact]
    public void NamesOf_NamesEachMessengerOnce_InTheOrderOfItsFirstWay()
    {
        // Arrange
        IConversationProviderInfo[] providers = [Import("Telegram"), Import("Signal"), Account("Telegram"), Import("WhatsApp")];

        // Act & Assert
        SignInMessenger.NamesOf(providers).Should().Be("Telegram, Signal and WhatsApp");
    }

    private sealed record Way(string ProviderName, string MessengerName, string? ImageSrc, bool AcceptsOwnApiCredentials) : IConversationProviderInfo
    {
        public string SignInTitle => string.Empty;

        public string SignInHint => string.Empty;

        public bool ImportsFile => !AcceptsOwnApiCredentials;

        public FileImportGuide? ImportGuide => null;
    }
}
