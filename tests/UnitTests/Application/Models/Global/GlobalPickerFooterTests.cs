using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalPickerFooterTests
{
    private static readonly GlobalRunWording Downloads = new(Downloads: true);
    private static readonly GlobalRunWording Reads = new(Downloads: false);

    [Fact]
    public void Footer_WithEveryChatNew_LeadsWithTheTime_AndOffersToStopAndResume()
    {
        // Arrange
        var estimate = new GlobalDownloadEstimate { MessagesToDownload = 175_124, EstimatedDuration = TimeSpan.FromMinutes(23) };
        var plan = new GlobalRunPlan { DownloadCount = 155 };

        // Act
        var time = GlobalPickerFooter.TimeOf(estimate, plan, selectedCount: 155, Downloads, "Telegram");
        var cover = GlobalPickerFooter.CoverOf(estimate, Downloads);

        // Assert
        time.Should().NotBeNull();
        time!.Value.Should().Be($"About {TimeSpan.FromMinutes(23).FormatEstimateRange()}");
        time.Label.Should().Be("estimated time · Telegram limits how fast messages can be downloaded");
        cover.Should().Be(new GlobalPickerCoverBar(
            "0 already covered", $"{NumberFormat.Integer(175_124)} to download", 0, HasMessages: true));
        GlobalPickerFooter.OffersStopAndResume(estimate, Downloads).Should().BeTrue();
    }

    [Fact]
    public void Footer_WithEveryChatUpToDate_SaysSo_AndOffersNoStop()
    {
        // Arrange
        var estimate = new GlobalDownloadEstimate { AlreadyCoveredMessages = 130_513 };
        var plan = new GlobalRunPlan { SkipCount = 155 };

        // Act
        var time = GlobalPickerFooter.TimeOf(estimate, plan, selectedCount: 155, Downloads, "Telegram");
        var cover = GlobalPickerFooter.CoverOf(estimate, Downloads);

        // Assert
        time.Should().NotBeNull();
        (time!.Value, time.Label).Should().Be(("Up to date", "nothing to download for the chats selected"));
        cover!.CoveredShare.Should().Be(1);
        cover.ToGet.Should().Be("0 to download");
        GlobalPickerFooter.OffersStopAndResume(estimate, Downloads).Should().BeFalse();
    }

    [Fact]
    public void Footer_WithAFewNewMessages_TellsAShortRun_AndSplitsTheBar()
    {
        // Arrange
        var estimate = new GlobalDownloadEstimate
        {
            AlreadyCoveredMessages = 300,
            MessagesToDownload = 100,
            EstimatedDuration = GlobalDownloadEstimate.TimePerRequest,
        };
        var plan = new GlobalRunPlan { RefreshCount = 1, SkipCount = 154 };

        // Act
        var time = GlobalPickerFooter.TimeOf(estimate, plan, selectedCount: 155, Downloads, "Telegram");
        var cover = GlobalPickerFooter.CoverOf(estimate, Downloads);

        // Assert
        time!.Value.Should().Be("Under a minute");
        cover!.CoveredShare.Should().Be(0.75);
        GlobalPickerFooter.OffersStopAndResume(estimate, Downloads).Should().BeTrue();
    }

    [Fact]
    public void Footer_WhenARunOnlyRecomputesWhatIsKept_SaysThereIsNothingToDownload_NotThatItIsUpToDate()
    {
        // Arrange
        var estimate = new GlobalDownloadEstimate { AlreadyCoveredMessages = 400 };
        var plan = new GlobalRunPlan { RefreshCount = 3 };

        // Act
        var time = GlobalPickerFooter.TimeOf(estimate, plan, selectedCount: 3, Downloads, "Telegram");

        // Assert
        time!.Value.Should().Be("Nothing to download");
    }

    [Fact]
    public void Footer_WhileMessagesAreCounted_OrWithNoChatSelected_TellsNoTime()
    {
        // Act
        var counting = GlobalPickerFooter.TimeOf(null, default, selectedCount: 3, Downloads, "Telegram");
        var nothingSelected = GlobalPickerFooter.TimeOf(new GlobalDownloadEstimate(), default, selectedCount: 0, Downloads, "Telegram");

        // Assert
        counting!.Label.Should().Be("estimated time · counting messages…");
        GlobalPickerFooter.CoverOf(null, Downloads).Should().BeNull();
        nothingSelected!.Value.Should().Be(Placeholder.Missing);
        GlobalPickerFooter.CoverOf(new GlobalDownloadEstimate(), Downloads)!.HasMessages.Should().BeFalse();
    }

    [Fact]
    public void Footer_WithChatsThatCouldNotBeCounted_EstimatesTheRest_AndSaysSo()
    {
        // Arrange
        var estimate = new GlobalDownloadEstimate { MessagesToDownload = 5_000, EstimatedDuration = TimeSpan.FromMinutes(23), UncountedChats = 1 };

        // Act
        var time = GlobalPickerFooter.TimeOf(estimate, new GlobalRunPlan { DownloadCount = 3 }, selectedCount: 3, Downloads, "Telegram");

        // Assert
        time!.Value.Should().Be($"About {TimeSpan.FromMinutes(23).FormatEstimateRange()}");
        time.Label.Should().Be("estimated time · 1 chat could not be counted, so it may take longer");
        GlobalPickerFooter.CoverOf(estimate, Downloads)!.ToGet.Should().Be($"{NumberFormat.Integer(5_000)} to download");
    }

    [Fact]
    public void Footer_WhenNoChatToDownloadCouldBeCounted_TellsNoTime_AndNotThatThereIsNothingToDownload()
    {
        // Act
        var time = GlobalPickerFooter.TimeOf(
            new GlobalDownloadEstimate { UncountedChats = 2 }, new GlobalRunPlan { DownloadCount = 2 }, selectedCount: 2, Downloads, "Telegram");

        // Assert
        (time!.Value, time.Label).Should().Be((Placeholder.Missing, "estimated time · 2 chats could not be counted"));
    }

    [Fact]
    public void Footer_OfAnImport_HasNoTime_AndSpeaksOfReading()
    {
        // Arrange
        var estimate = new GlobalDownloadEstimate { MessagesToDownload = 1_868, EstimatedDuration = TimeSpan.FromMinutes(2) };

        // Act & Assert
        GlobalPickerFooter.TimeOf(estimate, new GlobalRunPlan { DownloadCount = 15 }, selectedCount: 15, Reads, "Signal")
            .Should().BeNull();
        GlobalPickerFooter.CoverOf(estimate, Reads)!.ToGet.Should().Be($"{NumberFormat.Integer(1_868)} to read");
        GlobalPickerFooter.OffersStopAndResume(estimate, Reads).Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 0, 0, "chats selected")]
    [InlineData(152, 0, 0, "chats selected · all new")]
    [InlineData(0, 0, 152, "chats selected · all up to date")]
    [InlineData(0, 10, 0, "chats selected · refresh all")]
    [InlineData(0, 10, 142, "chats selected · refresh 10 · skip 142")]
    [InlineData(5, 0, 147, "chats selected · 5 new · skip 147")]
    [InlineData(5, 10, 137, "chats selected · 5 new · refresh 10 · skip 137")]
    public void SelectedChatsLabel_CarriesWhatTheRunWouldDo(int download, int refresh, int skip, string expected)
    {
        // Arrange
        var plan = new GlobalRunPlan { DownloadCount = download, RefreshCount = refresh, SkipCount = skip };

        // Act & Assert
        GlobalPickerFooter.SelectedChatsLabel(plan).Should().Be(expected);
    }
}
