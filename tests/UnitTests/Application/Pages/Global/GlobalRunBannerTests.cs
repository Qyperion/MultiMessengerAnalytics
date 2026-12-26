using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalRunBannerTests
{
    [Fact]
    public void Banner_ShowsOnlyWhileARunIsGoing()
    {
        // Arrange
        var banner = new Banner();
        var run = GlobalRuns.Of(100, 100);

        // Act & Assert
        banner.ShownRun.Should().BeNull();

        banner.SetRun(run);
        banner.ShownRun.Should().BeSameAs(run);

        run.Finish(cancelled: false);
        banner.ShownRun.Should().BeNull();
    }

    [Fact]
    public void Banner_CountsFinishedChats_AndTheOverallShare()
    {
        // Arrange
        var run = GlobalRuns.Of(100, 100, 200);
        run.BeginChat(0);

        // Act
        run.CompleteChat(0, new GlobalChatOutcome { Id = "first", Name = "first", Result = GlobalChatResult.Summarized });

        // Assert
        GlobalRunBannerComponent.Message(run).Should().Be("Summarizing your chats — 1 / 3 chats · 25%");
    }

    [Fact]
    public void ARunsStartAndEnd_AreEachPassedOnOnce_AndItsTicksNever()
    {
        // Arrange
        var banner = new Banner();
        banner.Initialize();
        var run = GlobalRuns.Of(100, 100);

        // Act
        var beforeTheRun = banner.StartedOrEnded();
        banner.SetRun(run);
        var start = banner.StartedOrEnded();
        var tick = banner.StartedOrEnded();
        run.Finish(cancelled: false);
        var end = banner.StartedOrEnded();
        var afterTheRun = banner.StartedOrEnded();

        // Assert
        new[] { beforeTheRun, start, tick, end, afterTheRun }.Should().Equal(false, true, false, true, false);
    }

    [Fact]
    public void ABannerOpenedMidRun_PassesOnOnlyItsEnd()
    {
        // Arrange
        var banner = new Banner();
        var run = GlobalRuns.Of(100, 100);
        banner.SetRun(run);
        banner.Initialize();

        // Act
        var tick = banner.StartedOrEnded();
        run.Finish(cancelled: false);
        var end = banner.StartedOrEnded();

        // Assert
        tick.Should().BeFalse();
        end.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, "The statistics below update when the run ends.")]
    [InlineData(false, null)]
    public void TheDescription_SpeaksOfTheStatisticsBelow_OnlyWhenThereAreAny(bool hasSummaries, string? expected)
    {
        // Arrange
        var banner = new Banner(hasSummaries);

        // Act & Assert
        banner.ShownDescription.Should().Be(expected);
    }

    private sealed class Banner : GlobalRunBannerComponent
    {
        public Banner(bool hasSummaries = false)
        {
            AppState = new ScopedAppState();
            HasSummaries = hasSummaries;
        }

        public GlobalLoadingProgress? ShownRun => Run;

        public string? ShownDescription => Description;

        public void SetRun(GlobalLoadingProgress run) => AppState.GlobalLoading = run;

        public void Initialize() => OnInitialized();

        public bool StartedOrEnded() => RunStartedOrEnded();
    }
}
