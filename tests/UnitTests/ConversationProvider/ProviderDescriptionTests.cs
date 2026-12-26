using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider;

/// <summary>A provider describes itself in three places: the way in the sign-in page offers, the factory a session is
/// opened by and the profile of its data. The compiler holds none of them to the others, and two ways into one
/// messenger live in assemblies that do not know each other.</summary>
public class ProviderDescriptionTests
{
    private const string ProviderAssemblyPrefix = "MultiMessengerAnalytics.ConversationProvider";

    // The made-up messenger of the browser tests ships in no host, so no account of it is held to these rules.
    private const string TestOnlyProviderAssembly = "MultiMessengerAnalytics.ConversationProvider.Synthetic";

    private sealed record Way(IConversationProviderInfo Info, IDataProviderFactory Factory, ProviderProfile Profile)
    {
        public string Name => Info.ProviderName;
    }

    private static async Task<IReadOnlyList<Way>> EveryWayInAsync()
    {
        using var telegram = new TelegramDataProvider(new FakeTelegramApiClient());
        return
        [
            new Way(
                new TelegramConversationProviderInfo(),
                new WTelegramProviderFactory(new TelegramApiSettings(), new RecordingApiCallRecorder()),
                telegram.Profile),
            await OfAFileAsync(new TelegramExportConversationProviderInfo(), new TelegramExportProviderFactory()),
            await OfAFileAsync(new InstagramConversationProviderInfo(), new InstagramProviderFactory()),
            await OfAFileAsync(new MessengerConversationProviderInfo(), new MessengerProviderFactory()),
            await OfAFileAsync(new SignalConversationProviderInfo(), new SignalProviderFactory()),
            await OfAFileAsync(new WhatsAppConversationProviderInfo(), new WhatsAppProviderFactory()),
        ];
    }

    // A session that has imported nothing yet already has its provider's profile.
    private static async Task<Way> OfAFileAsync(IConversationProviderInfo info, IDataProviderFactory factory)
    {
        var provider = await factory.Create("session", new RecordingConversationProviderCache(), TestContext.Current.CancellationToken);
        return new Way(info, factory, provider.Profile);
    }

    [Fact]
    public async Task EveryWayInTheSolutionHas_IsHeldToTheseRules()
    {
        // Arrange
        var described = typeof(ProviderDescriptionTests).Assembly.GetReferencedAssemblies()
            .Where(assembly => assembly.Name is { } name && name.StartsWith(ProviderAssemblyPrefix, StringComparison.Ordinal)
                && !string.Equals(name, TestOnlyProviderAssembly, StringComparison.Ordinal))
            .SelectMany(assembly => Assembly.Load(assembly).GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IConversationProviderInfo)));

        // Act
        var ways = await EveryWayInAsync();

        // Assert
        ways.Select(way => way.Info.GetType()).Should().BeEquivalentTo(described);
    }

    [Fact]
    public async Task AWayIn_NamesItsMessengerAsItsProfileDoes()
    {
        // Act
        var ways = await EveryWayInAsync();

        // Assert
        ways.Where(way => way.Info.MessengerName != way.Profile.MessengerName).Select(way => way.Name)
            .Should().BeEmpty("the sign-in page and the texts of a session name one messenger");
    }

    [Fact]
    public async Task AWayIn_IsNamedAsTheFactoryThatOpensItsSessions()
    {
        // Act
        var ways = await EveryWayInAsync();

        // Assert
        ways.Where(way => way.Info.ProviderName != way.Factory.ProviderName).Select(way => way.Name)
            .Should().BeEmpty("a session keeps the name of the way in, and its factory is found by that name");
    }

    [Fact]
    public async Task TheWaysIntoOneMessenger_CallItsOwnChatAndItsEmojiTheSame()
    {
        // Act
        var ways = await EveryWayInAsync();

        // Assert
        ways.GroupBy(way => way.Info.MessengerName)
            .Where(ofOneMessenger => ofOneMessenger
                .Select(way => (way.Profile.OwnChatName, way.Profile.CustomReactionEmoji))
                .Distinct()
                .Count() > 1)
            .Select(ofOneMessenger => ofOneMessenger.Key)
            .Should().BeEmpty("a file of a messenger and its live account are the same messenger");
    }

    [Fact]
    public async Task AWayInThroughAFile_NeitherLoadsHistoryNorSeesNewMessages()
    {
        // Arrange
        const ProviderCapabilities OfALiveAccount = ProviderCapabilities.RemoteHistory | ProviderCapabilities.LiveUpdates;

        // Act
        var ways = await EveryWayInAsync();

        // Assert
        ways.Where(way => way.Info.ImportsFile && (way.Profile.Capabilities & OfALiveAccount) != ProviderCapabilities.None)
            .Select(way => way.Name)
            .Should().BeEmpty("a file holds what it held when it was made");
    }

    [Fact]
    public async Task AWayInWithChannels_TellsTheirReactions()
    {
        // Act
        var ways = await EveryWayInAsync();

        // Assert
        ways.Where(way => way.Profile.ConversationKinds.HasFlag(ConversationKinds.Channels)
                          && !way.Profile.Data.HasFlag(ProviderData.Reactions))
            .Select(way => way.Name)
            .Should().BeEmpty("a channel's pages show its reactions without asking whether the source tells them");
    }
}
