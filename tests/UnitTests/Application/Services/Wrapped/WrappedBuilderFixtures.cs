using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

internal static class WrappedBuilderFixtures
{
    public static readonly User UserA = new() { Id = "1", FirstName = "Alice" };
    public static readonly User UserB = new() { Id = "2", FirstName = "Bob" };
    public static readonly User UserC = new() { Id = "3", FirstName = "Carol" };
    public static readonly string OwnerId = UserA.Id;

    public static WrappedYearData Build(
        DialogAnalysisResult history, int year, bool showCommonWords = false, StatisticsSettings? settings = null) =>
        new WrappedBuilder().Build(history, Slice(history, year, settings), OwnerId, "Bob", year, showCommonWords);

    public static DialogAnalysisResult Slice(DialogAnalysisResult history, int year, StatisticsSettings? settings = null) =>
        PeriodSliceService.BuildPeriodSlice(
            history, new PeriodBounds(new DateTime(year, 1, 1), new DateTime(year + 1, 1, 1)),
            settings ?? StatisticsSettings.Default, TestContext.Current.CancellationToken)!;

    public static DialogAnalysisResult Private(params Message[] messages) =>
        Analyses.PrivateChat("test", "Test", messages, [UserA, UserB]);

    public static DialogAnalysisResult Group(params Message[] messages) => new(
        "group", "Group", messages, [UserA, UserB, UserC], new StatisticsConfiguration(), DialogKind.Group);
}
