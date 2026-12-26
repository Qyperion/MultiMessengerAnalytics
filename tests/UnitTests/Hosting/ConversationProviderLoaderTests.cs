using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.Hosting;
using MultiMessengerAnalytics.Hosting.Exceptions;
using MultiMessengerAnalytics.Hosting.Settings;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting;

public class ConversationProviderLoaderTests
{
    private const string TestProviderAssemblyName = "MultiMessengerAnalytics.UnitTests";

    [Fact]
    public void LoadConversationProviders_WithEmptyEnabledConversationProviders_ReturnsEmptyCollection()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = [],
        };

        // Act
        var providers = ConversationProviderLoader.LoadConversationProviders(settings);

        // Assert
        providers.Should().BeEmpty();
    }

    [Fact]
    public void LoadConversationProviders_WithMissingProviderAssembly_ThrowsConversationProviderNotFoundException()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = ["Missing.ConversationProvider"],
        };

        // Act
        var act = () => ConversationProviderLoader.LoadConversationProviders(settings);

        // Assert
        act.Should().Throw<ConversationProviderNotFoundException>()
            .WithMessage("Conversation Provider 'Missing.ConversationProvider' not found!");
    }

    [Fact]
    public void LoadConversationProviders_WithProviderAssemblyName_LoadsAssemblyAndActivatesProvider()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = [TestProviderAssemblyName],
        };

        // Act
        var providers = ConversationProviderLoader.LoadConversationProviders(settings);

        // Assert
        providers.Should().ContainSingle()
            .Which.Should().BeOfType<LoaderTestConversationProvider>();
    }

    [Fact]
    public void LoadConversationProviders_WithTheInstagramAssemblyName_FindsItsProvider()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = ["MultiMessengerAnalytics.ConversationProvider.Instagram"],
        };

        // Act
        var providers = ConversationProviderLoader.LoadConversationProviders(settings);

        // Assert
        providers.Should().ContainSingle().Which.Should().BeOfType<InstagramConversationProvider>()
            .Which.GetConversationProviderInfo().ProviderName.Should().Be(InstagramConversationProviderInfo.Name);
    }

    [Fact]
    public void LoadConversationProviders_WithTheMessengerAssemblyName_FindsItsProvider()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = ["MultiMessengerAnalytics.ConversationProvider.Messenger"],
        };

        // Act
        var providers = ConversationProviderLoader.LoadConversationProviders(settings);

        // Assert
        providers.Should().ContainSingle().Which.Should().BeOfType<MessengerConversationProvider>()
            .Which.GetConversationProviderInfo().ProviderName.Should().Be(MessengerConversationProviderInfo.Name);
    }

    [Fact]
    public void LoadConversationProviders_WithTheSignalAssemblyName_FindsItsProvider()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = ["MultiMessengerAnalytics.ConversationProvider.Signal"],
        };

        // Act
        var providers = ConversationProviderLoader.LoadConversationProviders(settings);

        // Assert
        providers.Should().ContainSingle().Which.Should().BeOfType<SignalConversationProvider>()
            .Which.GetConversationProviderInfo().ProviderName.Should().Be(SignalConversationProviderInfo.Name);
    }

    [Fact]
    public void LoadConversationProviders_WithTheWhatsAppAssemblyName_FindsItsProvider()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = ["MultiMessengerAnalytics.ConversationProvider.WhatsApp"],
        };

        // Act
        var providers = ConversationProviderLoader.LoadConversationProviders(settings);

        // Assert
        providers.Should().ContainSingle().Which.Should().BeOfType<WhatsAppConversationProvider>()
            .Which.GetConversationProviderInfo().ProviderName.Should().Be(WhatsAppConversationProviderInfo.Name);
    }

    public sealed class LoaderTestConversationProvider : IConversationProvider
    {
        public void ConfigureServices(IServiceCollection services)
        {
        }

        public IConversationProviderInfo GetConversationProviderInfo()
        {
            return new LoaderTestConversationProviderInfo();
        }
    }

    private sealed class LoaderTestConversationProviderInfo : IConversationProviderInfo
    {
        public string ProviderName => "Test";

        public string MessengerName => "Test";

        public string ImageSrc => "test.png";

        public string SignInTitle => string.Empty;

        public string SignInHint => string.Empty;

        public bool AcceptsOwnApiCredentials => false;

        public bool ImportsFile => false;

        public FileImportGuide? ImportGuide => null;
    }
}
