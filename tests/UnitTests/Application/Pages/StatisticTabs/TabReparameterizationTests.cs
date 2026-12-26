using ApexCharts;

using AwesomeAssertions;

using BlazorECharts.Options;
using BlazorECharts.WordCloud;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections;
using System.Globalization;
using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

// Blazor reuses tab instances across dialog switches (no @key on DynamicComponent, two dialogs stay resident).
public class TabReparameterizationTests
{
    private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Fact]
    public async Task WordsTab_RebuildsTheCloudAndResetsSelectedUser_WhenStatisticsChanges()
    {
        // Arrange
        var users = MessagesBuilder.Authors();
        var statsA = BuildWordDialog(users, "alphaword");
        var statsB = BuildWordDialog(users, "omegaword");

        var tab = TestCircuit.Inject(new WordsStatisticsTabComponent());

        // Act
        await DriveAsync(tab, statsA);

        // Assert
        CloudWords(tab).Should().Contain("alphaword");

        SetMember(tab, "SelectedUser", "1");

        await DriveAsync(tab, statsB);

        GetMember<string>(tab, "SelectedUser").Should()
            .BeNull("a new dialog must reset the member selection so SelectedUserStatistics (.Single) cannot throw");

        var words = CloudWords(tab);
        words.Should().Contain("omegaword");
        words.Should().NotContain("alphaword", "the reused instance must not keep the previous dialog's words");
    }

    [Fact]
    public void WordComparisonTab_RebuildsTheComparison_WhenStatisticsChanges()
    {
        // Arrange
        var users = MessagesBuilder.Authors();
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());
        Drive(tab, BuildWordDialog(users, "alphaword"));
        ComparisonCategories(tab).Should().Contain("alphaword");

        // Act
        Drive(tab, BuildWordDialog(users, "omegaword"));

        // Assert
        var categories = ComparisonCategories(tab);
        categories.Should().Contain("omegaword");
        categories.Should().NotContain("alphaword", "the reused instance must not keep the previous dialog's words");
    }

    [Fact]
    public void MessagesSearchingTab_ResetsFiltersAndResults_WhenStatisticsChanges()
    {
        // Arrange
        var users = MessagesBuilder.Authors();
        var statsA = BuildDatedDialog(users, year: 2020);
        var statsB = BuildDatedDialog(users, year: 2023);

        var tab = TestCircuit.Inject(new MessagesSearchingTabComponent());
        Drive(tab, statsA);

        var search = GetMember<MessageSearchState>(tab, "Search");
        var previousOptions = search.TextSearchOptions;
        previousOptions.DateRange = [new DateTime(2020, 1, 1), new DateTime(2020, 12, 31)];
        search.TextResults.Show([]);

        // Act
        Drive(tab, statsB);

        // Assert
        search.TextSearchOptions.Should().NotBeSameAs(previousOptions);
        search.TextSearchOptions.DateRange.Should().BeNull("a new dialog starts with no date filter");
        search.TextResults.Performed.Should()
            .BeFalse("a new dialog must clear the previous dialog's search results");
    }

    [Fact]
    public void VolumeTrendsTab_DisplaySeriesGetter_IsMemoizedAndSideEffectFree()
    {
        // Arrange
        var stats = Analyses.Group(30, serviceMessages: true);

        var tab = TestCircuit.Inject(new VolumeTrendsTabComponent());
        Drive(tab, stats);

        var options = GetMember<ApexChartOptions<ChartPoint>>(tab, "MessagesOptions");

        // Act
        var colorsAfterParameterSet = options.Colors;

        // Assert
        colorsAfterParameterSet.Should().NotBeNullOrEmpty("group series colors are applied once in OnParametersSet");

        var series1 = GetMember<IReadOnlyList<ChartSeries>>(tab, "DisplayMessagesSeries");
        var series2 = GetMember<IReadOnlyList<ChartSeries>>(tab, "DisplayMessagesSeries");

        series2.Should().BeSameAs(series1, "the selected series are memoized per grouping");
        options.Colors.Should().BeSameAs(colorsAfterParameterSet,
            "reading the display-series getter must not re-assign chart options");
    }

    // Blazor-ApexCharts draws a chart's series only when the chart is created, so a new scope needs a new @key.
    [Fact]
    public void GlobalTab_ChartKey_ChangesWithANewResult_AndHoldsWhenTheSameResultIsRepassed()
    {
        // Arrange
        var privateResult = new GlobalAnalysisResult([]);
        var groupsResult = new GlobalAnalysisResult([]);
        var tab = TestCircuit.Inject(new GlobalOverviewTabComponent());

        // Act
        DriveGlobal(tab, privateResult);
        var privateKey = ChartKey(tab);

        DriveGlobal(tab, privateResult);
        var repassedKey = ChartKey(tab);

        DriveGlobal(tab, groupsResult);
        var groupsKey = ChartKey(tab);

        // Assert
        repassedKey.Should().Be(privateKey, "an unrelated re-render must not re-create the chart");
        groupsKey.Should().NotBe(privateKey, "a scope switch must re-create the chart over the new scope's data");
    }

    [Fact]
    public void GlobalSignalsTab_RebuildsTheSignals_WithANewResult()
    {
        // Arrange
        var privateDay = new DateTime(2026, 10, 17);
        var groupsDay = new DateTime(2026, 10, 16);
        var tab = TestCircuit.Inject(new GlobalSignalsTabComponent());

        // Act
        DriveGlobal(tab, ResultActiveOn(privateDay));
        var privateSignals = GetMember<GlobalSignalsView>(tab, "SignalsView");

        DriveGlobal(tab, ResultActiveOn(groupsDay));
        var groupsSignals = GetMember<GlobalSignalsView>(tab, "SignalsView");

        // Assert
        privateSignals.AsOf.Should().Be(privateDay);
        groupsSignals.AsOf.Should().Be(groupsDay, "the reused instance must not keep the previous scope's signals");
    }

    // A list refresh re-passes the same Result, only with a new fetch day.
    [Fact]
    public void GlobalSignalsTab_RebuildsTheSignals_WhenTheChatListIsRefreshed()
    {
        // Arrange
        var day = new DateTime(2026, 10, 17);
        var result = ResultActiveOn(day);
        var tab = TestCircuit.Inject(new GlobalSignalsTabComponent());

        // Act
        DriveGlobal(tab, result);
        var beforeRefresh = GetMember<GlobalSignalsView>(tab, "SignalsView");

        SetMember(tab, nameof(GlobalSignalsTabComponent.ChatListDay), day);
        DriveGlobal(tab, result);
        var afterRefresh = GetMember<GlobalSignalsView>(tab, "SignalsView");

        // Assert
        beforeRefresh.IsChatListBehind.Should().BeTrue("the tab started without a list day");
        afterRefresh.IsChatListBehind.Should().BeFalse("the reused instance must not keep the signals of the old list");
    }

    private static GlobalAnalysisResult ResultActiveOn(DateTime day) => new(
    [
        Summaries.Chat("1", first: day, last: day) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 1,
                MessagesPerDay = [new ChatSummaryDailyCount { Date = day, MessagesCount = 1 }],
            },
        },
    ]);

    private static DialogAnalysisResult BuildWordDialog(List<User> users, string word)
    {
        var text = string.Join(' ', Enumerable.Repeat(word, 5));
        var messages = Enumerable.Range(0, 6)
            .Select(i => new Message
            {
                FromId = i % 2 == 0 ? "1" : "2",
                Text = text,
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2021, 1, 1).AddDays(i),
            })
            .ToList();

        return Analyses.PrivateChat("d", "d", messages, users);
    }

    private static DialogAnalysisResult BuildDatedDialog(List<User> users, int year)
    {
        var messages = Enumerable.Range(0, 6)
            .Select(i => new Message
            {
                FromId = i % 2 == 0 ? "1" : "2",
                Text = "hello world",
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(year, 3, 1).AddDays(i),
            })
            .ToList();

        return Analyses.PrivateChat("d", "d", messages, users);
    }

    private static IReadOnlyList<string> ComparisonCategories(object tab)
    {
        var items = (IEnumerable)GetMember<object>(tab, "WordComparisonChartItems");
        return items.Cast<object>()
            .Select(item => (string)item.GetType().GetProperty("Category")!.GetValue(item)!)
            .Distinct()
            .ToList();
    }

    private static IReadOnlyList<string> CloudWords(object tab)
    {
        var option = GetMember<ChartOptions>(tab, "WordCloudOption");
        var cloud = (WordCloudSeriesOption)option.Series!.Value.Items.Single();
        return (cloud.Data ?? []).Select(word => word.Name).OfType<string>().ToList();
    }

    private static void Drive(StatisticsTabBase tab, DialogAnalysisResult stats)
    {
        SetStatistics(tab, stats);
        InvokeLifecycle(tab, "OnParametersSet");
    }

    private static async Task DriveAsync(StatisticsTabBase tab, DialogAnalysisResult stats)
    {
        SetStatistics(tab, stats);
        InvokeLifecycle(tab, "OnParametersSet");
        await (Task)typeof(ComponentBase)
            .GetMethod("OnParametersSetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(tab, null)!;
    }

    private static void SetStatistics(StatisticsTabBase tab, DialogAnalysisResult stats) =>
        typeof(StatisticsTabBase).GetProperty(nameof(StatisticsTabBase.Statistics))!.SetValue(tab, stats);

    private static void DriveGlobal(GlobalTabBase tab, GlobalAnalysisResult result)
    {
        typeof(GlobalTabBase).GetProperty(nameof(GlobalTabBase.Result))!.SetValue(tab, result);
        InvokeLifecycle(tab, "OnParametersSet");
    }

    private static string ChartKey(GlobalTabBase tab) =>
        (string)typeof(GlobalTabBase).GetMethod("ChartKey", MemberFlags)!.Invoke(tab, ["chart"])!;

    private static void InvokeLifecycle(object tab, string method) =>
        typeof(ComponentBase).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(tab, null);

    private static T GetMember<T>(object tab, string name)
    {
        var property = tab.GetType().GetProperty(name, MemberFlags);
        if (property is not null)
            return (T)property.GetGetMethod(nonPublic: true)!.Invoke(tab, null)!;

        return (T)tab.GetType().GetField(name, MemberFlags)!.GetValue(tab)!;
    }

    private static void SetMember(object tab, string name, object value)
    {
        var property = tab.GetType().GetProperty(name, MemberFlags);
        if (property is not null)
        {
            property.GetSetMethod(nonPublic: true)!.Invoke(tab, [value]);
            return;
        }

        tab.GetType().GetField(name, MemberFlags)!.SetValue(tab, value);
    }
}
