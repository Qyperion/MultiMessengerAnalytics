using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalRunLabelsTests
{
    [Fact]
    public void Outcome_NamesEveryStateAChatEndedIn_InTheTilesWords()
    {
        // Arrange
        var run = Finished(GlobalChatResult.Summarized, GlobalChatResult.Skipped, GlobalChatResult.Skipped,
            GlobalChatResult.Empty, GlobalChatResult.Removed, GlobalChatResult.Failed);

        // Act
        var outcome = GlobalRunLabels.Outcome(run);

        // Assert
        outcome.Should().Be("1 summarized · 2 already up to date · 1 empty · 1 removed · 1 failed.");
    }

    [Fact]
    public void Outcome_AlwaysSaysHowManyWereSummarized_AndLeavesOutTheOtherStatesNoChatEndedIn()
    {
        // Arrange
        var run = Finished(GlobalChatResult.Skipped);

        // Act
        var outcome = GlobalRunLabels.Outcome(run);

        // Assert
        outcome.Should().Be("0 summarized · 1 already up to date.");
    }

    [Fact]
    public void Outcome_GroupsTheThousands()
    {
        // Arrange
        using var _ = CultureScope.Use("en-US");
        var run = Finished([.. Enumerable.Repeat(GlobalChatResult.Skipped, 1_200)]);

        // Act
        var outcome = GlobalRunLabels.Outcome(run);

        // Assert
        outcome.Should().Be("0 summarized · 1,200 already up to date.");
    }

    [Fact]
    public void PlanBreakdown_GroupsTheThousands()
    {
        // Arrange
        using var _ = CultureScope.Use("en-US");
        var plan = new GlobalRunPlan { DownloadCount = 1_200, RefreshCount = 2_300, SkipCount = 3 };

        // Act
        var breakdown = GlobalRunLabels.PlanBreakdown(plan);

        // Assert
        breakdown.Should().Be("1,200 new · refresh 2,300 · skip 3");
    }

    private static GlobalLoadingProgress Finished(params GlobalChatResult[] results)
    {
        var run = GlobalRuns.Of([.. results.Select(_ => 10)]);
        for (int index = 0; index < results.Length; index++)
            run.CompleteChat(index, new GlobalChatOutcome { Id = "chat", Name = "chat", Result = results[index] });
        run.Finish(cancelled: false);
        return run;
    }
}
