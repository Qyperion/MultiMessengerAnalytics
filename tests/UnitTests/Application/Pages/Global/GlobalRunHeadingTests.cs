using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalRunHeadingTests
{
    [Fact]
    public void ARunThatLostAChat_IsFinished_NotComplete_AndItsRingIsNotGreen()
    {
        // Arrange
        var run = GlobalRuns.Of(100, 200);
        run.CompleteChat(0, Outcome("0", GlobalChatResult.Summarized));
        run.CompleteChat(1, Outcome("1", GlobalChatResult.Failed));

        // Act
        run.Finish(cancelled: false);
        var view = new RunView(run);

        // Assert
        view.HeadingText.Should().Be("Global summary finished");
        view.Ring.Should().Be(GlobalRunColors.Failed);
    }

    [Fact]
    public void ARunWithoutFailures_IsComplete_AndItsRingIsGreen()
    {
        // Arrange
        var run = GlobalRuns.Of(100);
        run.CompleteChat(0, Outcome("0", GlobalChatResult.Summarized));

        // Act
        run.Finish(cancelled: false);
        var view = new RunView(run);

        // Assert
        view.HeadingText.Should().Be("Global summary complete");
        view.Ring.Should().Be(GlobalRunColors.Done);
    }

    [Fact]
    public void AStoppedRun_SaysSo_EvenWithAFailure()
    {
        // Arrange
        var run = GlobalRuns.Of(100, 200);
        run.CompleteChat(0, Outcome("0", GlobalChatResult.Failed));

        // Act
        run.Finish(cancelled: true);
        var view = new RunView(run);

        // Assert
        view.HeadingText.Should().Be("Run stopped");
        view.Ring.Should().Be(GlobalRunColors.InProgress);
    }

    [Fact]
    public void ARunAskedToStop_SaysItIsStopping_AndPromisesNeitherATimeNorANotification()
    {
        // Arrange
        var run = GlobalRuns.Of(100, 200);
        run.AssignDownloadWeights([100, 200]);
        var view = new RunView(run);
        var before = (view.HeadingText, view.Caption, view.Subtitle);

        // Act
        run.RequestCancellation();

        // Assert
        before.HeadingText.Should().Be("Summarizing your chats…");
        before.Caption.Should().EndWith("left");
        before.Subtitle.Should().Contain("notification");
        view.HeadingText.Should().Be("Stopping…");
        view.Caption.Should().EndWith("elapsed");
        view.Subtitle.Should().Be("Private chats · 2 chats");
    }

    private static GlobalChatOutcome Outcome(string id, GlobalChatResult result) =>
        new() { Id = id, Name = $"chat {id}", Result = result };

    private sealed class RunView : GlobalRunViewComponent
    {
        public RunView(GlobalLoadingProgress run) => Run = run;

        public string HeadingText => Heading;
        public string Ring => RingColor;
        public string Caption => RingCaption;
        public string Subtitle => RunSubtitle;
    }
}
