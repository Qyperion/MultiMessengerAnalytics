using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Shared;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Shared;

public class GlobalRunChipTests
{
    [Fact]
    public void Chip_ShowsOnlyWhileARunIsGoing_AndNeverOnTheRunPage()
    {
        // Arrange
        var navigation = new TestNavigationManager("http://localhost/dialogs");
        var chip = new Chip(navigation);
        var run = GlobalRuns.Of(100, 100);

        // Act & Assert
        chip.Run.Should().BeNull();

        chip.SetRun(run);
        chip.Run.Should().BeSameAs(run);

        navigation.NavigateTo("/global/loading");
        chip.Run.Should().BeNull();

        navigation.NavigateTo("/global/statistics?scope=groups");
        chip.Run.Should().BeSameAs(run);

        run.Finish(cancelled: false);
        chip.Run.Should().BeNull();
    }

    [Fact]
    public void Chip_ShowsTheOverallShare_AndCountsFinishedChatsInItsHint()
    {
        // Arrange
        var run = GlobalRuns.Of(100, 100, 200);
        run.BeginChat(0);

        // Act
        run.CompleteChat(0, new GlobalChatOutcome { Id = "first", Name = "first", Result = GlobalChatResult.Summarized });

        // Assert
        Chip.Percent(run).Should().Be("25%");
        Chip.Width(run).Should().Be("25%");
        Chip.HintOf(run).Should().Be("1 / 3 chats done");
    }

    private sealed class Chip : GlobalRunChipComponent
    {
        public Chip(NavigationManager navigation)
        {
            AppState = new ScopedAppState();
            Navigation = navigation;
        }

        public GlobalLoadingProgress? Run => ShownRun;

        public void SetRun(GlobalLoadingProgress run) => AppState.GlobalLoading = run;

        public static string Percent(GlobalLoadingProgress run) => PercentLabel(run);

        public static string Width(GlobalLoadingProgress run) => BarWidth(run);

        public static string HintOf(GlobalLoadingProgress run) => Hint(run);
    }
}
