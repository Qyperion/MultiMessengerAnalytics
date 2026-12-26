using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalRunNowCardTests
{
    [Fact]
    public void ProcessingGif_ShowsOnlyWhileTheCurrentChatIsSummarized()
    {
        // Arrange
        var run = GlobalRuns.Of(100);
        var view = new RunView(run);

        // Act
        var betweenChats = view.GifClass;
        run.BeginChat(0);
        var preparing = view.GifClass;
        run.EnterStage(GlobalChatStage.DownloadingNew);
        var downloading = view.GifClass;
        run.EnterStage(GlobalChatStage.Summarizing);
        var summarizing = view.GifClass;

        // Assert
        betweenChats.Should().Contain("global-run-now-gif-idle");
        preparing.Should().Contain("global-run-now-gif-idle");
        downloading.Should().Contain("global-run-now-gif-idle");
        summarizing.Should().Be("global-run-now-gif");
    }

    [Fact]
    public void WaitLine_WhileTheMessengerAsksToWait_CountsTheSecondsDown_AndAfterItTheStageReturns()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
        var run = GlobalRuns.Of(100);
        var view = new RunView(run, clock);
        run.BeginChat(0);
        run.EnterStage(GlobalChatStage.Downloading);

        // Act
        run.BeginProviderWait(new ProviderWait("Lumen", clock.GetUtcNow() + TimeSpan.FromSeconds(30)));
        var atTheStart = view.StageLine;
        clock.Advance(TimeSpan.FromSeconds(12));
        var later = view.StageLine;
        run.EndProviderWait();
        var after = view.StageLine;

        // Assert
        atTheStart.Should().Be("Lumen asked to wait — resuming in 30s");
        later.Should().Be("Lumen asked to wait — resuming in 18s");
        after.Should().Be(GlobalRunLabels.StageLabel(GlobalChatStage.Downloading, downloads: true));
        view.NextChatLine.Should().BeNull();
    }

    [Fact]
    public void WaitLine_OnceTheRunIsAskedToStop_CountsNothingDown()
    {
        // Arrange
        var run = GlobalRuns.Of(100);
        var view = new RunView(run);
        run.BeginChat(0);
        run.EnterStage(GlobalChatStage.Downloading);
        run.BeginProviderWait(new ProviderWait("Lumen", DateTimeOffset.UtcNow + TimeSpan.FromMinutes(3)));

        // Act
        run.RequestCancellation();

        // Assert
        view.StageLine.Should().Be(GlobalRunLabels.StageLabel(GlobalChatStage.Downloading, downloads: true));
        view.NextChatLine.Should().BeNull();
    }

    private sealed class RunView : GlobalRunViewComponent
    {
        public RunView(GlobalLoadingProgress run, TimeProvider? clock = null)
        {
            Run = run;
            AppState = new ScopedAppState();
            Clock = clock ?? TimeProvider.System;
        }

        public string GifClass => NowGifClass(Run.CurrentChat);

        public string StageLine => CurrentStageLine;

        public string? NextChatLine => WaitLine;
    }
}
