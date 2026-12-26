using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class PeriodSliceStateTests
{
    private static readonly DialogAnalysisResult History = Analyses.Private();
    private static readonly DialogAnalysisResult Slice = Analyses.DegenerateGroup();
    private static readonly DateOnly Today = new(2026, 5, 20);
    private static readonly PeriodBounds Year2024 = BoundsOf(AnalysisPeriod.OfYear(2024), Today);
    private static readonly PeriodBounds Year2025 = BoundsOf(AnalysisPeriod.OfYear(2025), Today);

    [Fact]
    public async Task Request_ShowsTheSlice_OnlyOnceItsWorkHasRun()
    {
        // Arrange
        var state = new PeriodSliceState();
        int readyCalls = 0;
        var work = state.Request(History, Year2024, _ => Task.FromResult<DialogAnalysisResult?>(Slice), () =>
        {
            readyCalls++;
            return Task.CompletedTask;
        });

        // Act
        var shownBefore = state.Shown(History, Year2024);
        await work!();

        // Assert
        shownBefore.Should().BeNull();
        state.Shown(History, Year2024).Should().BeSameAs(Slice);
        state.IsEmpty(History, Year2024).Should().BeFalse();
        state.Shown(History, Year2025).Should().BeNull();
        readyCalls.Should().Be(1);
    }

    [Fact]
    public void Request_ForThePairAlreadyAskedFor_ReturnsNoNewWork()
    {
        // Arrange
        var state = new PeriodSliceState();
        state.Request(History, Year2024, _ => Task.FromResult<DialogAnalysisResult?>(Slice), () => Task.CompletedTask);

        // Act
        var again = state.Request(History, Year2024, _ => Task.FromResult<DialogAnalysisResult?>(Slice), () => Task.CompletedTask);

        // Assert
        again.Should().BeNull();
    }

    [Fact]
    public async Task Request_ForANewPair_CancelsTheSliceInFlight_SoItNeverLands()
    {
        // Arrange
        var state = new PeriodSliceState();
        CancellationToken firstToken = default;
        bool firstReady = false;
        var first = state.Request(History, Year2024, token =>
        {
            firstToken = token;
            return Task.FromResult<DialogAnalysisResult?>(Slice);
        }, () =>
        {
            firstReady = true;
            return Task.CompletedTask;
        });
        state.Request(History, Year2025, _ => Task.FromResult<DialogAnalysisResult?>(Slice), () => Task.CompletedTask);

        // Act
        await first!();

        // Assert
        firstToken.IsCancellationRequested.Should().BeTrue();
        firstReady.Should().BeFalse();
        state.Shown(History, Year2024).Should().BeNull();
        state.Shown(History, Year2025).Should().BeNull();
    }

    [Fact]
    public async Task Request_ForAPeriodWithoutMessages_ReadsAsEmpty()
    {
        // Arrange
        var state = new PeriodSliceState();
        var work = state.Request(History, Year2024, _ => Task.FromResult<DialogAnalysisResult?>(null), () => Task.CompletedTask);

        // Act
        var emptyBefore = state.IsEmpty(History, Year2024);
        await work!();

        // Assert
        emptyBefore.Should().BeFalse();
        state.IsEmpty(History, Year2024).Should().BeTrue();
        state.Shown(History, Year2024).Should().BeNull();
    }

    [Fact]
    public async Task Cancel_DropsTheSliceInFlight_AndForgetsThePair()
    {
        // Arrange
        var state = new PeriodSliceState();
        var work = state.Request(History, Year2024, _ => Task.FromResult<DialogAnalysisResult?>(Slice), () => Task.CompletedTask);

        // Act
        state.Cancel();
        await work!();
        var again = state.Request(History, Year2024, _ => Task.FromResult<DialogAnalysisResult?>(Slice), () => Task.CompletedTask);

        // Assert
        state.Shown(History, Year2024).Should().BeNull();
        again.Should().NotBeNull();
    }

    [Fact]
    public async Task TheNextDay_AsksForTheLastMonthsAnew_AndKeepsAYear()
    {
        // Arrange
        var lastMonths = new PeriodSliceState();
        var year = new PeriodSliceState();
        await RequestOn(lastMonths, AnalysisPeriod.LastThreeMonths, Today)!();
        await RequestOn(year, AnalysisPeriod.OfYear(2024), Today)!();
        var tomorrow = Today.AddDays(1);

        // Act
        var shownTomorrow = lastMonths.Shown(History, BoundsOf(AnalysisPeriod.LastThreeMonths, tomorrow));
        var lastMonthsWork = RequestOn(lastMonths, AnalysisPeriod.LastThreeMonths, tomorrow);
        var yearWork = RequestOn(year, AnalysisPeriod.OfYear(2024), tomorrow);

        // Assert
        shownTomorrow.Should().BeNull();
        lastMonthsWork.Should().NotBeNull();
        yearWork.Should().BeNull();
        year.Shown(History, BoundsOf(AnalysisPeriod.OfYear(2024), tomorrow)).Should().BeSameAs(Slice);
    }

    private static Func<Task>? RequestOn(PeriodSliceState state, AnalysisPeriod period, DateOnly today) =>
        state.Request(History, BoundsOf(period, today), _ => Task.FromResult<DialogAnalysisResult?>(Slice), () => Task.CompletedTask);

    private static PeriodBounds BoundsOf(AnalysisPeriod period, DateOnly today) =>
        period.Bounds(today) ?? throw new InvalidOperationException("The whole history has no bounds.");
}
