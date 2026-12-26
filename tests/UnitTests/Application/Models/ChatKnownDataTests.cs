using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ChatKnownDataTests
{
    private const ProviderData AtMost = ProviderData.ReplyLinks | ProviderData.Seconds | ProviderData.Edits;

    private readonly ProtoBufSerializationService _serializer = new();

    private T RoundTrip<T>(T value) => (T)_serializer.Deserialize(_serializer.Serialize(value), typeof(T));

    private static ConversationDescriptor DialogListing(ProviderData? data) =>
        ConversationDescriptor.FromDialog(new DtoDialog { Id = new DialogId { Id = "d" }, Data = data });

    [Fact]
    public void AChat_IsAnalyzedUnderWhatItLists()
    {
        // Arrange
        var appState = ProviderAppState.Telling(AtMost);

        // Act
        var configuration = appState.AnalysisConfigurationOf(DialogListing(ProviderData.Seconds));

        // Assert
        configuration.KnownData.Should().Be(SourceData.Seconds);
        appState.AnalysisConfiguration.KnownData.Should().Be(SourceData.ReplyLinks | SourceData.Seconds | SourceData.Edits);
    }

    [Fact]
    public void AChatThatListsNothing_IsAnalyzedUnderWhatItsProviderTells()
    {
        // Arrange
        var appState = ProviderAppState.Telling(AtMost);

        // Act
        var configuration = appState.AnalysisConfigurationOf(DialogListing(data: null));

        // Assert
        configuration.KnownData.Should().Be(appState.AnalysisConfiguration.KnownData);
    }

    [Fact]
    public void AChatTellingLessThanItsProvider_NamesItsOwnSourceInTheNote()
    {
        // Arrange
        var analysis = Dialog().ToldOnly(ProviderData.Edits);

        // Act
        var narrower = new SessionsProbe(analysis, ProviderAppState.Telling(AtMost)).Note;
        var asItsProvider = new SessionsProbe(analysis, ProviderAppState.Telling(ProviderData.Edits)).Note;

        // Assert
        narrower.Should().Be(MissingDataNotes.For(ProviderData.Seconds, profile: null, MissingDataNotes.ThisChatsSource));
        asItsProvider.Should().Be(ProviderSets.NoteFor(ProviderData.Seconds));
    }

    [Fact]
    public void AScope_TellsWhatEveryOneOfItsChatsTold()
    {
        // Arrange
        var summaries = new[]
        {
            new ChatSummary { DialogId = "a", KnownData = SourceData.ReplyLinks | SourceData.Seconds },
            new ChatSummary { DialogId = "b", KnownData = SourceData.Seconds | SourceData.Edits },
        };

        // Act
        var known = GlobalAnalysisResult.KnownDataOf(summaries, atMost: SourceData.All & ~SourceData.Edits, ofUnlisted: SourceData.None);

        // Assert
        known.Should().Be(SourceData.Seconds);
    }

    [Fact]
    public void ASummaryKeepingNoListOfItsOwn_CountsAsAChatThatListsNothing()
    {
        // Arrange
        var summaries = new[]
        {
            new ChatSummary { DialogId = "a", KnownData = SourceData.Seconds | SourceData.Edits },
            new ChatSummary { DialogId = "b", KnownData = null },
        };

        // Act
        var known = GlobalAnalysisResult.KnownDataOf(summaries, atMost: SourceData.All, ofUnlisted: SourceData.Edits);

        // Assert
        known.Should().Be(SourceData.Edits);
        GlobalAnalysisResult.KnownDataOf([], atMost: SourceData.Seconds, ofUnlisted: SourceData.None).Should().Be(SourceData.Seconds);
    }

    [Fact]
    public void TheKindsOfAChat_SurviveTheCache_AndAnUnlistedOneStaysUnlisted()
    {
        // Act
        var listed = RoundTrip(new DtoChat { Id = "g", Data = ProviderData.ReplyLinks | ProviderData.Forwards | ProviderData.Seconds });
        var unlisted = RoundTrip(new DtoDialog { Id = new DialogId { Id = "d" } });
        var none = RoundTrip(new DtoDialog { Id = new DialogId { Id = "d" }, Data = ProviderData.None });

        // Assert
        listed.Data.Should().Be(ProviderData.ReplyLinks | ProviderData.Forwards | ProviderData.Seconds);
        unlisted.Data.Should().BeNull();
        none.Data.Should().Be(ProviderData.None);
    }

    [Fact]
    public void WhatASummaryWasBuiltUnder_SurvivesTheCache()
    {
        // Arrange
        var summary = new ChatSummary { DialogId = "d", KnownData = SourceData.ReplyLinks | SourceData.Seconds };

        // Act
        var restored = RoundTrip(CachedChatSummary.FromSummary(summary, DateTime.UtcNow)).ToStored().Summary;
        var older = RoundTrip(CachedChatSummary.FromSummary(summary with { KnownData = null }, DateTime.UtcNow)).ToStored().Summary;

        // Assert
        restored.KnownData.Should().Be(SourceData.ReplyLinks | SourceData.Seconds);
        older.KnownData.Should().BeNull();
    }

    [Fact]
    public void ASummary_KeepsWhatItsChatTold()
    {
        // Arrange
        var analysis = Dialog().ToldOnly(ProviderData.Seconds | ProviderData.ReplyLinks);

        // Act
        var summary = Summaries.Of(analysis, analysis.Users[0].Id);

        // Assert
        summary.KnownData.Should().Be(SourceData.Seconds | SourceData.ReplyLinks);
    }

    private static DialogAnalysisResult Dialog()
    {
        var (messages, users) = CharacterizationDialog.Build();
        return new DialogAnalysisResult("d", "Dialog", messages, users, new StatisticsConfiguration(), DialogKind.Private);
    }

    private sealed class SessionsProbe : SessionStatisticsTabComponent
    {
        public SessionsProbe(DialogAnalysisResult statistics, ScopedAppState appState)
        {
            Statistics = statistics;
            AppState = appState;
        }

        public string? Note => SecondsNote;
    }
}
