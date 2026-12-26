using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalPickerGuideTests
{
    private static readonly GlobalRunWording Downloads = new(Downloads: true);
    private static readonly GlobalRunWording Reads = new(Downloads: false);

    private static GlobalDownloadEstimate Taking(TimeSpan duration) => new() { EstimatedDuration = duration };

    [Theory]
    [InlineData(true, "Telegram", "Bots, the Telegram service chat and Saved Messages are off by default.")]
    [InlineData(false, "Telegram", "The Telegram service chat and Saved Messages are off by default.")]
    [InlineData(true, null, "Bots and Saved Messages are off by default.")]
    [InlineData(false, null, "Saved Messages is off by default.")]
    public void GlobalPicker_NamesWhatItLeavesOff_OnlyOfWhatTheMessengerHas(bool botsOff, string? serviceChatOf, string expected) =>
        GlobalPickerGuide.OffByDefault(botsOff, serviceChatOf, ProviderProfile.DefaultOwnChatName).Should().Be(expected);

    [Fact]
    public void GlobalPicker_CallsTheChatWithOneselfWhatTheMessengerCallsIt() =>
        GlobalPickerGuide.OffByDefault(botsOff: false, serviceChatOf: null, "Your own chat")
            .Should().Be("Your own chat is off by default.");

    [Fact]
    public void HowItWorks_OfAFirstRun_TimesTheDownload_ThenSummarizes_ThenOpensTheChatsFromThisComputer()
    {
        // Arrange
        var duration = TimeSpan.FromMinutes(23);

        // Act
        var steps = GlobalPickerGuide.HowItWorks(Downloads, cachesMessages: true, isFirstRun: true, Taking(duration), "Telegram");

        // Assert
        steps.Select(step => step.Kicker).Should().Equal(
            $"Step 1 · about {duration.FormatEstimateRange()}", "Step 2 · on this computer", "Afterwards");
        steps.Select(step => step.Title).Should().Equal("Download once", "Summarize", "Chats open from this computer");
        steps[0].Text.Should().Contain("Telegram limits how fast");
        steps[2].Text.Should().Be(GlobalStartCard.OpensWithoutDownloadingAgain);
    }

    [Fact]
    public void HowItWorks_OfAFirstRun_SaysWhileTheMessagesAreCounted_AndAShortRunAsUnderAMinute()
    {
        // Act
        var counting = GlobalPickerGuide.HowItWorks(Downloads, cachesMessages: true, isFirstRun: true, null, "Telegram");
        var underAMinute = GlobalPickerGuide.HowItWorks(Downloads, cachesMessages: true, isFirstRun: true, Taking(TimeSpan.FromSeconds(40)), "Telegram");

        // Assert
        counting[0].Kicker.Should().Be("Step 1 · counting messages");
        underAMinute[0].Kicker.Should().Be("Step 1 · under a minute");
    }

    [Fact]
    public void HowItWorks_OfAFirstRunWhoseChatsCouldNotBeCounted_TellsNoTime()
    {
        // Act
        var steps = GlobalPickerGuide.HowItWorks(
            Downloads, cachesMessages: true, isFirstRun: true, new GlobalDownloadEstimate { UncountedChats = 2 }, "Telegram");

        // Assert
        steps[0].Kicker.Should().Be("Step 1");
    }

    [Fact]
    public void HowItWorks_OfALaterRun_LeavesTheTimeOut_ForTheSelectionIsMostlyUpToDate()
    {
        // Act
        var steps = GlobalPickerGuide.HowItWorks(Downloads, cachesMessages: true, isFirstRun: false, Taking(TimeSpan.Zero), "Telegram");

        // Assert
        steps[0].Kicker.Should().Be("Step 1");
    }

    [Fact]
    public void HowItWorks_WithoutKeptMessages_PromisesNoOpeningFromThisComputer_AndLeadsToTheSetting()
    {
        // Act
        var steps = GlobalPickerGuide.HowItWorks(Downloads, cachesMessages: false, isFirstRun: true, Taking(TimeSpan.FromMinutes(5)), "Telegram");

        // Assert
        steps[0].Title.Should().Be("Download");
        steps[2].Title.Should().Be(GlobalStartCard.DownloadsAgain.Title);
        steps[2].SettingsLink.Should().Be(AppRoutes.Settings);
        steps.Should().NotContain(step => step.Text == GlobalStartCard.OpensWithoutDownloadingAgain);
    }

    [Fact]
    public void HowItWorks_OfAnImport_ReadsTheExport_AndSpeaksOfNoDownload()
    {
        // Act
        var steps = GlobalPickerGuide.HowItWorks(Reads, cachesMessages: true, isFirstRun: true, Taking(TimeSpan.FromMinutes(5)), "Signal");

        // Assert
        steps.Select(step => step.Title).Should().Equal("Read the export", "Summarize", "Later runs refresh what changed");
        steps[0].Text.Should().Be(GlobalStartCard.ReadFromTheExport);
        steps.Should().NotContain(step => step.Title.Contains("download", StringComparison.OrdinalIgnoreCase)
                                          || step.Text.Contains("download", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(true, true, "Each chat is downloaded once; later runs fetch only what changed.")]
    [InlineData(true, false, "Each chat is downloaded and summarized; later runs skip the chats whose summary is still current.")]
    [InlineData(false, true, "Each chat is read from the imported export; later runs refresh only what changed.")]
    public void LaterRuns_PromisesASingleDownloadOnlyWhenTheMessagesAreKept(bool downloads, bool cachesMessages, string expected) =>
        GlobalPickerGuide.LaterRuns(new GlobalRunWording(downloads), cachesMessages).Should().Be(expected);
}
