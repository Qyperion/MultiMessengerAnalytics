using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class VoiceMessageAnalysisTabTests
{
    [Fact]
    public void ASourceWithoutVideoMessages_WithNoneSent_SaysThereAreNoVoiceMessages()
    {
        // Arrange
        var stats = Conversation(DialogKind.Private, voiceMessages: 0, videoMessages: 0).WithMediaTypes(MediaType.VoiceMsg);

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.HasAny.Should().BeFalse();
        tab.NoneText.Should().Be("No voice messages in this chat.");
    }

    [Fact]
    public void Group_WithoutVideoMessages_LeavesOutTheVideoAndTotalColumns()
    {
        // Arrange
        var tab = new TestTab(Conversation(DialogKind.Group, videoMessages: 0));

        // Act
        var breakdown = tab.Breakdown;

        // Assert
        tab.Kinds.Should().Be((true, false, false));
        breakdown.ColumnTitles.Should().NotContain("Total");
        breakdown.ShownColumns.Select(index => breakdown.ColumnTitles[index])
            .Should().Equal("Voice messages", "Voice duration", "Share of messages", "Voice size");
    }

    [Fact]
    public void Group_WithoutVoiceMessages_LeavesOutTheVoiceAndTotalColumns()
    {
        // Arrange
        var tab = new TestTab(Conversation(DialogKind.Group, voiceMessages: 0));

        // Act
        var breakdown = tab.Breakdown;

        // Assert
        tab.Kinds.Should().Be((false, true, false));
        breakdown.ShownColumns.Select(index => breakdown.ColumnTitles[index])
            .Should().Equal("Video messages (circles)", "Video duration", "Share of messages");
    }

    [Fact]
    public void Private_WithoutVideoMessages_DropsTheVideoAndCombinedRows()
    {
        // Arrange & Act
        var tab = new TestTab(Conversation(DialogKind.Private, videoMessages: 0));

        // Assert
        tab.RowNames.Should().Equal(
            "Voice messages", "Share of messages", "Voice duration", "Average voice duration", "Duration coverage",
            "Voice messages size", "Average voice size");
    }

    [Theory]
    [InlineData(DialogKind.Private)]
    [InlineData(DialogKind.Group)]
    public void BothKinds_KeepEveryRowAndColumn(DialogKind kind)
    {
        // Arrange & Act
        var tab = new TestTab(Conversation(kind));

        // Assert
        tab.Kinds.Should().Be((true, true, true));
        tab.RowNames.Should().HaveCount(13).And.Contain(["Video messages (circles)", "Total voice & video"]);
        tab.Breakdown.ShownColumns.Select(index => tab.Breakdown.ColumnTitles[index])
            .Should().Equal("Voice messages", "Video messages (circles)", "Total", "Voice/video duration", "Share of messages", "Voice size");
    }

    [Theory]
    [InlineData(DialogKind.Private)]
    [InlineData(DialogKind.Group)]
    public void NeitherKind_SaysThereAreNone(DialogKind kind)
    {
        // Arrange & Act
        var tab = new TestTab(Conversation(kind, voiceMessages: 0, videoMessages: 0));

        // Assert
        tab.HasAny.Should().BeFalse();
        tab.NoneText.Should().Be("No voice or video messages in this chat.");
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void EitherKind_KeepsTheTiles(int voiceMessages, int videoMessages)
    {
        // Arrange & Act
        var tab = new TestTab(Conversation(DialogKind.Private, voiceMessages, videoMessages));

        // Assert
        tab.HasAny.Should().BeTrue();
    }

    [Fact]
    public void ASourceWithoutVideoMessages_NamesTheTabAndTheTableForVoiceAlone()
    {
        // Arrange
        var stats = Conversation(DialogKind.Private, videoMessages: 0).WithMediaTypes(MediaType.VoiceMsg);

        // Act
        var title = VoiceTabTitle(stats);

        // Assert
        title.Should().Be("Voice messages");
        new TestTab(stats).Labels.ByUser.Should().Be("Voice messages by user");
    }

    [Fact]
    public void ASourceWithVideoMessages_KeepsTheNames_EvenInAChatWithoutAny()
    {
        // Arrange
        var stats = Conversation(DialogKind.Private, videoMessages: 0);

        // Act
        var title = VoiceTabTitle(stats);

        // Assert
        title.Should().Be("Voice/video messages");
        new TestTab(stats).Labels.ByUser.Should().Be("Voice & video by user");
    }

    private static string VoiceTabTitle(DialogAnalysisResult stats) => DialogStatTabs
        .VisibleFor(stats, ownerUserId: null, showDebug: false)
        .Single(tab => tab.Key == "media").Children
        .Single(tab => tab.Key == "voiceStats").Title;

    [Fact]
    public void Private_FromASourceWithoutFileDetails_KeepsOnlyTheCounts_AndSaysSo()
    {
        // Arrange
        var stats = Conversation(DialogKind.Private, videoMessages: 0).ToldOnly(ProviderSets.AllData & ~ProviderData.MediaDetails);

        // Act
        var tab = new TestTab(stats, ProviderAppState.Telling(ProviderData.None));

        // Assert
        tab.RowNames.Should().Equal("Voice messages", "Share of messages");
        tab.Sizes.Should().Be((false, false));
        tab.ShowsDurations.Should().BeFalse();
        tab.ShowsNoDurationsCard.Should().BeFalse();
        tab.Note.Should().Be(ProviderSets.NoteFor(ProviderData.MediaDetails));
    }

    [Fact]
    public void Group_FromASourceWithoutFileDetails_LeavesOutDurationAndSizeColumns()
    {
        // Arrange
        var stats = Conversation(DialogKind.Group, videoMessages: 0).ToldOnly(ProviderSets.AllData & ~ProviderData.MediaDetails);

        // Act
        var breakdown = new TestTab(stats).Breakdown;

        // Assert
        breakdown.ShownColumns.Select(index => breakdown.ColumnTitles[index])
            .Should().Equal("Voice messages", "Share of messages");
    }

    [Fact]
    public void ASourceWithFileDetails_ButNoLengths_StillSaysItHasNone()
    {
        // Arrange & Act
        var tab = new TestTab(Conversation(DialogKind.Private, voiceMessages: 0, videoMessages: 0, untimedVoiceMessages: 1));

        // Assert
        tab.ShowsNoDurationsCard.Should().BeTrue();
        tab.Note.Should().BeNull();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void DurationCoverage_IsATileOnlyWhileSomeLengthsAreUnknown(int untimedVoiceMessages, bool expected)
    {
        // Arrange & Act
        var tab = new TestTab(Conversation(DialogKind.Private, untimedVoiceMessages: untimedVoiceMessages));

        // Assert
        tab.ShowsCoverageTile.Should().Be(expected);
        tab.RowNames.Should().Contain("Duration coverage");
    }

    [Fact]
    public void DurationCoverage_TileAndRowExplainItWithTheGlossaryText()
    {
        // Arrange & Act
        var tab = new TestTab(Conversation(DialogKind.Private));

        // Assert
        tab.CoverageHint.Should().Be(MetricHelp.Hint(MetricKey.DurationCoverage));
        tab.TooltipOf("Duration coverage").Should().Be(tab.CoverageHint);
    }

    [Fact]
    public void ASideThatSentNone_HasNoAverageSizeAndNoCoverage_NorARatio()
    {
        // Arrange
        List<Message> messages =
        [
            Msg("u1", new DateTime(2024, 5, 1, 9, 0, 0), new Media { Type = MediaType.VoiceMsg, Size = 4_000, DurationSeconds = 3 }),
            Msg("u2", new DateTime(2024, 5, 1, 9, 1, 0), media: null),
        ];

        // Act
        var tab = new TestTab(Analyses.PrivateChat("c", "Chat", messages, TestUsers.AliceAndBob()));

        // Assert
        foreach (string row in new[] { "Average voice size", "Duration coverage" })
        {
            tab.CellsOf(row)[1].Should().Be("—", row);
            tab.CellsOf(row)[0].Should().NotBe("—", row);
            tab.RatioOf(row).Should().Be("—", row);
        }
        tab.CellsOf("Voice messages")[1].Should().Be("0");
        tab.CellsOf("Share of messages")[1].Should().Be("0%", "the side's own messages are the base");
    }

    // Every member sends voice and video messages, so a column blank for one kind is blank for all.
    private static DialogAnalysisResult Conversation(
        DialogKind kind, int voiceMessages = 2, int videoMessages = 2, int untimedVoiceMessages = 0)
    {
        var users = Enumerable.Range(1, kind == DialogKind.Group ? 4 : 2)
            .Select(i => new User { Id = $"u{i}", FirstName = $"U{i}", LastName = "X" })
            .ToList();
        var start = new DateTime(2024, 5, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>();
        foreach (var user in users)
        {
            messages.Add(Msg(user.Id, start.AddMinutes(messages.Count), media: null));
            for (int i = 0; i < voiceMessages; i++)
                messages.Add(Msg(user.Id, start.AddMinutes(messages.Count), new Media { Type = MediaType.VoiceMsg, Size = 4_000, DurationSeconds = 3 }));
            for (int i = 0; i < videoMessages; i++)
                messages.Add(Msg(user.Id, start.AddMinutes(messages.Count), new Media { Type = MediaType.VideoMsg, Size = 90_000, DurationSeconds = 8 }));
            for (int i = 0; i < untimedVoiceMessages; i++)
                messages.Add(Msg(user.Id, start.AddMinutes(messages.Count), new Media { Type = MediaType.VoiceMsg, Size = 4_000 }));
        }

        return new DialogAnalysisResult("c", "Chat", messages, users, new StatisticsConfiguration(), kind);
    }

    private static Message Msg(string from, DateTime date, Media? media) => new()
    {
        MessageId = string.Create(CultureInfo.InvariantCulture, $"{from}-{date:HHmm}"),
        FromId = from,
        Date = date,
        Text = media is null ? "hi" : string.Empty,
        Media = media ?? new Media(),
    };

    private sealed class TestTab : VoiceMessageAnalysisTabComponent
    {
        public TestTab(DialogAnalysisResult stats, ScopedAppState? appState = null)
        {
            AppState = appState ?? new ScopedAppState();
            Statistics = stats;
            OnParametersSet();
        }

        public (bool Voice, bool Video, bool Both) Kinds => (ShowVoice, ShowVideo, ShowBothKinds);

        public bool HasAny => HasVoiceOrVideoMessages;

        public string NoneText => NoVoiceOrVideoText;

        public GroupBreakdown Breakdown => VoiceBreakdown;

        public IReadOnlyList<string> RowNames => [.. TableStats.Select(row => row.StatName)];

        public bool ShowsCoverageTile => PartialDurationCoverage is not null;

        public IReadOnlyList<string> CellsOf(string rowName) =>
            [.. UsersStatistics.Select(TableStats.Single(row => row.StatName == rowName).ValueFunc)];

        public string RatioOf(string rowName) =>
            ParticipantRatio.Format(TableStats.Single(row => row.StatName == rowName), UsersStatistics[0], UsersStatistics[1]);

        public VoiceLabels Labels => VoiceLabels;

        public (bool Voice, bool Video) Sizes => (ShowVoiceSize, ShowVideoSize);

        public bool ShowsDurations => HasDurationData;

        public bool ShowsNoDurationsCard => ShowsNoDurations;

        public string? Note => MediaDetailsNote;

        public string CoverageHint => DurationCoverageHint;

        public string? TooltipOf(string rowName) => TableStats.Single(row => row.StatName == rowName).Tooltip;
    }
}
