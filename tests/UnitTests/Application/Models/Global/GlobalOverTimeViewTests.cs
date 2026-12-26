using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalOverTimeViewTests
{
    private static ChatSummarySide Side(int messages, params (int Year, int Month, int Messages, long Chars)[] monthly) => new()
    {
        MessagesCount = messages,
        MonthlyActivity = monthly
            .Select(month => new ChatSummaryMonthlyActivity
            {
                Year = month.Year,
                Month = month.Month,
                MessagesCount = month.Messages,
                CharsCount = month.Chars,
            })
            .ToList(),
    };

    private static ChatSummary Chat(
        string dialogId,
        DateTime first,
        DateTime last,
        ChatSummarySide all,
        ChatSummarySide? owner = null,
        ChatSummarySide? others = null) => Summaries.Chat(dialogId, first: first, last: last) with
        {
            Owner = owner ?? new ChatSummarySide(),
            Others = others ?? new ChatSummarySide(),
            All = all,
        };

    private static readonly DateOnly YearsLater = new(2026, 5, 20);

    private static GlobalOverTimeView View(params ChatSummary[] summaries) => ViewOn(YearsLater, summaries);

    private static GlobalOverTimeView ViewOn(DateOnly today, params ChatSummary[] summaries) =>
        new(Summaries.Result(summaries), DialogKind.Private, today);

    [Theory]
    [InlineData(DialogKind.Private, "Partners")]
    [InlineData(DialogKind.Group, "Other members")]
    public void ScopeActivity_NamesTheOtherSideAfterTheScope(DialogKind scope, string othersName)
    {
        // Act
        var view = new GlobalOverTimeView(new GlobalAnalysisResult([]), scope, YearsLater);

        // Assert
        view.ScopeActivity(ActivityChartGrouping.Month).Select(series => series.Name).Should().Equal("Me", othersName, "All");
    }

    private static IReadOnlyList<OverTimePoint> AllScope(GlobalOverTimeView view, ActivityChartGrouping grouping) =>
        view.ScopeActivity(grouping).Single(series => series.Name == "All").Points;

    [Fact]
    public void MonthlyActivity_IsDense_ZeroFillingGapPeriods()
    {
        // Arrange
        var chat = Chat("a", new DateTime(2021, 1, 10), new DateTime(2021, 3, 20),
            Side(12, (2021, 1, 5, 50), (2021, 3, 7, 70)));

        // Act
        var points = AllScope(View(chat), ActivityChartGrouping.Month);

        // Assert
        points.Select(point => point.Label).Should().Equal("Jan 2021", "Feb 2021", "Mar 2021");
        points.Select(point => point.Messages).Should().Equal(5, 0, 7);
        points.Select(point => point.Chars).Should().Equal(50, 0, 70);
    }

    [Fact]
    public void QuarterAndYear_RollUpTheMonthlyBuckets()
    {
        // Arrange
        var chat = Chat("a", new DateTime(2021, 1, 1), new DateTime(2021, 4, 30),
            Side(12, (2021, 1, 3, 0), (2021, 2, 4, 0), (2021, 4, 5, 0)));
        var view = View(chat);

        // Act
        var quarters = AllScope(view, ActivityChartGrouping.Quarter);

        // Assert
        quarters.Select(point => point.Label).Should().Equal("Q1 2021", "Q2 2021");
        quarters.Select(point => point.Messages).Should().Equal(7, 5);

        var years = AllScope(view, ActivityChartGrouping.Year);
        years.Select(point => point.Label).Should().Equal("2021");
        years.Select(point => point.Messages).Should().Equal(12);
    }

    [Fact]
    public void StackedByChat_FoldsTheTailIntoOthers_AndSumsToTheAllLine()
    {
        // Arrange
        var busiest = Chat("busy", new DateTime(2021, 1, 1), new DateTime(2021, 2, 28),
            Side(30, (2021, 1, 20, 0), (2021, 2, 10, 0)));
        var second = Chat("second", new DateTime(2021, 1, 1), new DateTime(2021, 2, 28),
            Side(9, (2021, 1, 4, 0), (2021, 2, 5, 0)));
        var third = Chat("third", new DateTime(2021, 1, 1), new DateTime(2021, 2, 28),
            Side(3, (2021, 1, 1, 0), (2021, 2, 2, 0)));
        var view = View(busiest, second, third);

        // Act
        var stacked = view.StackedByChat(ActivityChartGrouping.Month, topK: 1);

        // Assert
        stacked.Select(series => series.Name).Should().Equal(GlobalPresentationContext.ResolveChatName(view.Result.ChatRows[0].Summary), "Others (2)");
        var others = stacked.Single(series => series.IsOthers);
        others.Name.Should().Be("Others (2)");
        // Tail volume lands in Others: (4+1) in Jan, (5+2) in Feb.
        others.Points.Select(point => point.Messages).Should().Equal(5, 7);

        var allLine = AllScope(view, ActivityChartGrouping.Month);
        for (int period = 0; period < allLine.Count; period++)
            stacked.Sum(series => series.Points[period].Messages).Should().Be(allLine[period].Messages);
    }

    [Fact]
    public void StackedByChat_TellsTwoChatsOfOneNameApart()
    {
        // Arrange
        var busiest = Chat("busy", new DateTime(2021, 1, 1), new DateTime(2021, 2, 28),
            Side(30, (2021, 1, 20, 0), (2021, 2, 10, 0))) with
        { Name = "Alex" };
        var second = Chat("second", new DateTime(2021, 1, 1), new DateTime(2021, 2, 28),
            Side(9, (2021, 1, 4, 0), (2021, 2, 5, 0))) with
        { Name = "Alex" };
        var view = View(second, busiest);

        // Act
        var stacked = view.StackedByChat(ActivityChartGrouping.Month, topK: 2);

        // Assert
        stacked.Select(series => series.Name).Should().Equal("Alex", "Alex 2");
        stacked.Select(series => series.Points.Sum(point => point.Messages)).Should().Equal(30, 9);
    }

    [Fact]
    public void StackedByChat_AndTheRiver_ShowTheOneChatPastTheTopByName()
    {
        // Arrange
        var busiest = Chat("busy", new DateTime(2021, 1, 1), new DateTime(2021, 1, 31), Side(30, (2021, 1, 30, 0)));
        var last = Chat("last", new DateTime(2021, 1, 1), new DateTime(2021, 1, 31), Side(4, (2021, 1, 4, 0)));
        var view = View(busiest, last);

        // Act
        var stacked = view.StackedByChat(ActivityChartGrouping.Month, topK: 1);
        var bands = view.ThemeRiverBands(topK: 1).Select(band => band.EntityId);

        // Assert
        stacked.Select(series => series.Name).Should().Equal(view.Result.ChatRows.Select(row => GlobalPresentationContext.ResolveChatName(row.Summary)));
        stacked.Should().NotContain(series => series.IsOthers);
        bands.Should().Equal(view.Result.ChatRows.Select(GlobalPresentationContext.ChatKey));
    }

    private static GlobalOverTimeView FourChatsOverThreeMonths() => View(
        Chat("busy", new DateTime(2021, 1, 1), new DateTime(2021, 3, 31), Side(130, (2021, 1, 60, 0), (2021, 2, 10, 0), (2021, 3, 60, 0))),
        Chat("second", new DateTime(2021, 1, 1), new DateTime(2021, 3, 31), Side(125, (2021, 1, 30, 0), (2021, 2, 5, 0), (2021, 3, 90, 0))),
        Chat("third", new DateTime(2021, 1, 1), new DateTime(2021, 3, 31), Side(59, (2021, 1, 30, 0), (2021, 2, 1, 0), (2021, 3, 28, 0))),
        Chat("fourth", new DateTime(2021, 1, 1), new DateTime(2021, 3, 31), Side(41, (2021, 1, 20, 0), (2021, 2, 1, 0), (2021, 3, 20, 0))));

    [Fact]
    public void RanksByChat_PlaceTheStackedChatsAmongThemselves_AndLeaveOthersWithoutALine()
    {
        // Arrange
        var stacked = FourChatsOverThreeMonths().StackedByChat(ActivityChartGrouping.Month, topK: 2);

        // Act
        var ranks = GlobalOverTimeView.RanksByChat(stacked, ["#111111", "#222222", "#999999"], minMessages: 50);

        // Assert
        ranks.Lines.Select(line => line.Name).Should().Equal(stacked.Take(2).Select(series => series.Name));
        ranks.Lines[0].Places.Select(place => place?.Rank).Should().Equal(1, null, 2);
        ranks.Lines[1].Places.Select(place => place?.Rank).Should().Equal(2, null, 1);
        ranks.Lines[1].Places[2]!.Messages.Should().Be(90);
    }

    [Fact]
    public void RanksByChat_JudgeAQuietPeriodByAllChatsTogether_TheFoldedTailIncluded()
    {
        // Arrange: February has 17 messages in all, 10 of them in the one ranked chat.
        var stacked = FourChatsOverThreeMonths().StackedByChat(ActivityChartGrouping.Month, topK: 1);

        // Act
        var quietFebruary = GlobalOverTimeView.RanksByChat(stacked, ["#111111", "#999999"], minMessages: 50);
        var everyMonth = GlobalOverTimeView.RanksByChat(stacked, ["#111111", "#999999"], minMessages: 17);

        // Assert
        quietFebruary.QuietRuns.Should().Equal((1, 1));
        everyMonth.QuietRuns.Should().BeEmpty();
        everyMonth.Lines.Should().ContainSingle().Which.Places.Select(place => place?.Rank).Should().Equal(1, 1, 1);
    }

    [Fact]
    public void RanksByChat_KeepEachChatsColorFromTheStackedView()
    {
        // Arrange
        var stacked = FourChatsOverThreeMonths().StackedByChat(ActivityChartGrouping.Month, topK: 2);
        string[] stackedColors = ["#111111", "#222222", "#999999"];

        // Act
        var ranks = GlobalOverTimeView.RanksByChat(stacked, stackedColors, minMessages: 1);

        // Assert
        ranks.Lines.Select(line => (line.Name, line.Color)).Should().Equal(
            stacked.Take(2).Select((series, index) => (series.Name, stackedColors[index])));
    }

    [Fact]
    public void RanksByChat_WithoutChats_AreEmpty()
    {
        // Act & Assert
        GlobalOverTimeView.RanksByChat([], [], minMessages: 50).HasPlaces.Should().BeFalse();
    }

    [Fact]
    public void ThemeRiverBands_AreTopKPlusOthers_MonthlyKeyed()
    {
        // Arrange
        var busiest = Chat("busy", new DateTime(2021, 1, 1), new DateTime(2021, 2, 28),
            Side(30, (2021, 1, 20, 0), (2021, 2, 10, 0)));
        var quiet = Chat("quiet", new DateTime(2021, 1, 1), new DateTime(2021, 1, 31),
            Side(4, (2021, 1, 4, 0)));
        var quieter = Chat("quieter", new DateTime(2021, 1, 1), new DateTime(2021, 1, 31),
            Side(3, (2021, 1, 3, 0)));
        var view = View(busiest, quiet, quieter);

        // Act
        var bands = view.ThemeRiverBands(topK: 1);

        // Assert
        bands.Select(band => band.EntityId).Should().Equal(
            GlobalPresentationContext.ChatKey(view.Result.ChatRows[0]), GlobalOverTimeView.OthersKey);
        bands[1].MonthlyCounts[new DateOnly(2021, 1, 1)].Should().Be(7);
    }

    [Fact]
    public void YearOverYear_NeedsTwoDataYears()
    {
        // Arrange & Act
        var single = Chat("a", new DateTime(2021, 1, 1), new DateTime(2021, 6, 30),
            Side(10, (2021, 1, 10, 0)));

        // Assert
        View(single).HasYearOverYear.Should().BeFalse();

        var spanning = Chat("b", new DateTime(2020, 1, 1), new DateTime(2021, 6, 30),
            Side(20, (2020, 1, 10, 0), (2021, 1, 10, 0)));
        View(spanning).HasYearOverYear.Should().BeTrue();
    }

    [Fact]
    public void PartialPeriods_AreTheFirstPeriodAndTheOneOfTheLastActiveDay()
    {
        // Arrange: active from 10 January 2021 to 20 March 2022.
        var all = new ChatSummarySide
        {
            MessagesCount = 3,
            MonthlyActivity = Side(3, (2021, 1, 1, 10), (2021, 6, 1, 10), (2022, 3, 1, 10)).MonthlyActivity,
            MessagesPerDay =
            [
                new() { Date = new DateTime(2021, 1, 10), MessagesCount = 1 },
                new() { Date = new DateTime(2021, 6, 1), MessagesCount = 1 },
                new() { Date = new DateTime(2022, 3, 20), MessagesCount = 1 },
            ],
        };
        var chat = Chat("a", new DateTime(2021, 1, 10, 12, 0, 0), new DateTime(2022, 3, 20, 12, 0, 0), all);

        // Act
        var goingOn = ViewOn(new DateOnly(2022, 3, 31), chat);
        var monthOver = ViewOn(new DateOnly(2022, 4, 1), chat);
        var yearOver = ViewOn(YearsLater, chat);

        // Assert
        goingOn.PartialPeriods(ActivityChartGrouping.Month).NotesByLabel.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["Jan 2021"] = "from 10 January",
            ["Mar 2022"] = "in progress",
        });
        monthOver.PartialPeriods(ActivityChartGrouping.Month).NotesByLabel.Should().Contain("Mar 2022", "to 20 March");
        monthOver.YearlyPartialPeriods.NotesByLabel.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["2021"] = "from 10 January",
            ["2022"] = "in progress",
        });
        yearOver.YearlyPartialPeriods.NotesByLabel.Should().Contain("2022", "to 20 March");
    }

    [Fact]
    public void YearRows_NameThePartialYears_AndSayWhyTheChangesTheyTakePartInAreNotWholeYear()
    {
        // Arrange: active from 10 January 2021 to 20 March 2023.
        var all = new ChatSummarySide
        {
            MessagesCount = 3,
            MonthlyActivity = Side(3, (2021, 1, 1, 10), (2022, 6, 1, 10), (2023, 3, 1, 10)).MonthlyActivity,
            MessagesPerDay =
            [
                new() { Date = new DateTime(2021, 1, 10), MessagesCount = 1 },
                new() { Date = new DateTime(2022, 6, 1), MessagesCount = 1 },
                new() { Date = new DateTime(2023, 3, 20), MessagesCount = 1 },
            ],
        };
        var view = View(Chat("a", new DateTime(2021, 1, 10, 12, 0, 0), new DateTime(2023, 3, 20, 12, 0, 0), all));

        // Act
        var rows = new GlobalOverTimeView(view.Result, DialogKind.Private, new DateOnly(2023, 5, 1)).YearRows;
        var yearsLater = view.YearRows;

        // Assert
        rows.Select(row => row.Activity.Year).Should().Equal(2021, 2022, 2023);
        rows.Select(row => row.PartialNote).Should().Equal("from 10 January", null, "in progress");
        yearsLater.Select(row => row.PartialNote).Should().Equal("from 10 January", null, "to 20 March");
        rows.Select(row => row.ChangeNote).Should().Equal(
            null,
            "Compared with 2021 from 10 January, when the first chat began.",
            "Compared with the whole of 2022; 2023 is not over yet.");
        yearsLater[^1].ChangeNote.Should().Be("Compared with the whole of 2022; the last message was on 20 March 2023.");
        new GlobalOverTimeView(view.Result, DialogKind.Private, YearsLater, historyGoesOn: false).YearRows[^1].ChangeNote.Should().Be(
            "Compared with the whole of 2022; the data ends on 20 March 2023.");
    }

    [Fact]
    public void NoActivity_YieldsEmptyAxisAndNoActivityFlag()
    {
        // Arrange
        var empty = Chat("a", default, default, new ChatSummarySide());

        // Act
        var view = View(empty);

        // Assert
        view.HasActivity.Should().BeFalse();
        view.ScopeActivity(ActivityChartGrouping.Month).Should().OnlyContain(series => series.Points.Count == 0);
    }
}
