using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs.DialogStatsFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class DialogStatsTodayTests
{
    [Fact]
    public void AChatOfASessionWhoseChatsEndApart_StandsOnItsOwnLastDay_NotOnTheSessionsNewestFile()
    {
        // Arrange
        var stats = BuildPrivate();
        var lastDay = DateOnly.FromDateTime(stats.WholeDialogStatistics.DateStatistics.LastMessageDay);
        var page = BuildComponent("p", stats);
        page.UseImport(lastDay.AddDays(400).ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc), chatsEndApart: true);

        // Act
        var shown = page.GetShownPeriod();

        // Assert
        shown.Today.Should().Be(lastDay);
        shown.CoveredDays(stats.FirstCoveredDay).End.Should().Be(lastDay.ToDateTime(TimeOnly.MinValue));
    }

    [Fact]
    public void AChatOfAnExportOfTheWholeAccount_StandsOnTheDayTheSessionsDataEnds()
    {
        // Arrange
        var stats = BuildPrivate();
        var lastDay = DateOnly.FromDateTime(stats.WholeDialogStatistics.DateStatistics.LastMessageDay);
        var page = BuildComponent("p", stats);
        page.UseImport(lastDay.AddDays(400).ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc), chatsEndApart: false);

        // Act & Assert
        page.GetShownPeriod().Today.Should().Be(lastDay.AddDays(400));
    }

    [Fact]
    public async Task APageLeftOpenIntoANewDay_CountsTheLastMonthsAnew_WithItsNextRender()
    {
        // Arrange
        var stats = BuildPrivate();
        var page = new OpenPage(stats);
        page.StandOn(stats.WholeDialogStatistics.DateStatistics.LastMessageDay);
        using var renderer = new BareRenderer();
        await renderer.ShowAsync(page);
        var yesterdays = await page.SliceAsync();

        // Act
        page.StandOn(stats.WholeDialogStatistics.DateStatistics.LastMessageDay.AddDays(1));
        await renderer.Dispatcher.InvokeAsync(page.Rerender);

        // Assert
        (await page.SliceAsync()).Should().NotBeSameAs(yesterdays);
    }

    private sealed class OpenPage : DialogStatsComponent
    {
        public OpenPage(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            AppState.Residency.PublishStatistics("p", stats);
            AppState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.None };
            DialogId = "p";
            Navigation = new TestNavigationManager("http://localhost/dialogs/p/statistics?period=3m");
            PeriodSliceService = new PeriodSliceService();
        }

        public void StandOn(DateTime day) => AppState.Services.DataEndsAtUtc = DateTime.SpecifyKind(day.AddHours(12), DateTimeKind.Utc);

        public void Rerender() => StateHasChanged();

        /// <summary>The page draws nothing until the slice of the day it stands on is there.</summary>
        public async Task<DialogAnalysisResult> SliceAsync()
        {
            for (int attempt = 0; attempt < 500; attempt++)
            {
                if (ShownStatistics is { } slice)
                    return slice;

                await Task.Delay(10, TestContext.Current.CancellationToken);
            }

            throw new TimeoutException("The page never asked for the slice.");
        }
    }

#pragma warning disable BL0006 // The HTML renderer never tells a component that it has rendered, and that is what the page acts on.
    private sealed class BareRenderer() : Renderer(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public Task ShowAsync(IComponent component) =>
            Dispatcher.InvokeAsync(() => RenderRootComponentAsync(AssignRootComponentId(component)));

        protected override void HandleException(Exception exception) => throw exception;

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
    }
#pragma warning restore BL0006
}
