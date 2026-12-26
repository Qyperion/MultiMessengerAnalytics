using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class KnownDataTests
{
    [Fact]
    public void BeforeTheProviderIsSet_TheSessionKnowsEverything() =>
        new CircuitServices().KnownData.Should().Be(SourceData.All);

    [Fact]
    public void TheSession_KnowsWhatItsProviderTells()
    {
        // Arrange
        var services = new CircuitServices { DataProvider = new FakeDataProvider { Data = ProviderData.ReplyLinks | ProviderData.Edits } };

        // Act & Assert
        services.KnownData.Should().Be(SourceData.ReplyLinks | SourceData.Edits);
    }

    [Fact]
    public void AnAnalysisOfTheSession_IsComputedUnderItsSettingsAndWhatItsProviderTells()
    {
        // Arrange
        var appState = ProviderAppState.Telling(ProviderData.Calls | ProviderData.CallKinds);
        appState.StatisticsSettings = StatisticsSettings.Default with { MonologueMinLength = 7 };

        // Act
        var configuration = appState.AnalysisConfiguration;

        // Assert
        configuration.Should().Be(
            appState.StatisticsSettings.ToConfiguration() with { KnownData = SourceData.Calls | SourceData.CallKinds });
        configuration.MonologueMinLength.Should().Be(7);
    }

    [Fact]
    public void ATab_AsksTheShownAnalysis_NotTheSession()
    {
        // Arrange
        var known = Analyses.Private();
        var unknown = known.ToldOnly(ProviderSets.AllData & ~ProviderData.Albums);

        // Act
        var overAnAnalysisThatKnows = new MediaTab(known, ProviderAppState.Telling(ProviderData.None));
        var overAnAnalysisThatDoesNot = new MediaTab(unknown, ProviderAppState.Telling(ProviderSets.AllData));

        // Assert
        overAnAnalysisThatKnows.Note.Should().BeNull();
        overAnAnalysisThatDoesNot.Note.Should().Be(
            MissingDataNotes.For(ProviderData.Albums, profile: null, MissingDataNotes.ThisChatsSource),
            "the session tells albums, so only this chat lacks them");
    }

    [Fact]
    public void ATabOfASessionThatTellsNothing_SaysWhatItsAnalysisLacks_InTheSourcesWords()
    {
        // Arrange
        var statistics = Analyses.Private().ToldOnly(ProviderData.None);

        // Act
        var note = new MediaTab(statistics, ProviderAppState.Telling(ProviderData.None)).Note;

        // Assert
        note.Should().Be(ProviderSets.NoteFor(ProviderData.Albums | ProviderData.MediaDetails | ProviderData.StickerPacks | ProviderData.InlineBots | ProviderData.Polls));
    }

    [Fact]
    public void TheConversationPanel_KnowsWhatItsAnalysisKnows()
    {
        // Arrange
        var dialog = Analyses.Private().ToldOnly(ProviderData.ReplyLinks);
        var channel = new ChannelAnalysisResult(
            "chan1", "Dev News", [Post("1", new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc), text: "first")],
            new StatisticsConfiguration { KnownData = SourceData.PostCounters });

        var none = new Dictionary<string, string>();

        // Act
        var ofDialog = ConversationSource.Of(dialog, none, ownerId: null, withinPeriod: false, none);
        var ofChannel = ConversationSource.Of(channel);

        // Assert
        ofDialog.Tells(SourceData.ReplyLinks).Should().BeTrue();
        ofDialog.Tells(SourceData.CallKinds).Should().BeFalse();
        ofChannel.Tells(SourceData.PostCounters).Should().BeTrue();
        ofChannel.Tells(SourceData.CallKinds).Should().BeFalse();
    }

    private sealed class MediaTab : MediaStatisticsTabComponent
    {
        public MediaTab(DialogAnalysisResult statistics, ScopedAppState appState)
        {
            AppState = appState;
            Statistics = statistics;
        }

        public string? Note => LeftOutNote;
    }
}
