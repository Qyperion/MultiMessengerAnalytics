using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalChatsViewTests
{
    private static ChatSummary Chat(string dialogId, int allMessagesCount, DialogKind kind = DialogKind.Private) =>
        Summaries.Chat(dialogId, allMessagesCount, kind) with { Name = $"Chat {dialogId}" };

    private static GlobalChatsView View(params ChatSummary[] summaries) => View(Summaries.Result(summaries));

    private static GlobalChatsView View(GlobalAnalysisResult result) => new(result, new GlobalChatNames(result));

    [Fact]
    public void Rows_AreBusiestFirst_AndCarryTheKindQualifiedKey()
    {
        // Arrange & Act
        var view = View(Chat("small", 10), Chat("big", 100), Chat("mid", 40));

        // Assert
        view.Rows.Select(row => row.DialogId).Should().Equal("big", "mid", "small");
        view.Rows[0].ChatKey.Should().Be($"{(int)DialogKind.Private}:big");
    }

    [Fact]
    public void Rows_DeriveSharesAndAveragesFromTheSummarySides()
    {
        // Arrange & Act
        var chat = Chat("a", 100) with
        {
            Owner = new ChatSummarySide { MessagesCount = 60, CharsCount = 600, TextMessagesCount = 10 },
            Others = new ChatSummarySide { MessagesCount = 40, CharsCount = 400, TextMessagesCount = 8 },
            All = new ChatSummarySide { MessagesCount = 100, CharsCount = 1000, TextMessagesCount = 18 },
        };

        var row = View(chat, Chat("b", 100)).Rows.Single(candidate => candidate.DialogId == "a");

        // Assert
        row.MessagesSharePercentage.Should().BeApproximately(50, 1e-9);
        row.MyMessagesSharePercentage.Should().BeApproximately(60, 1e-9);
        row.MyAverageMessageLength.Should().BeApproximately(60, 1e-9);
        row.TheirAverageMessageLength.Should().BeApproximately(50, 1e-9);
    }

    [Fact]
    public void Rows_HaveNoAverageLength_ForASideThatWroteNoText()
    {
        // Arrange & Act
        var chat = Chat("a", 3) with
        {
            Owner = new ChatSummarySide { MessagesCount = 2 },
            Others = new ChatSummarySide { MessagesCount = 1, CharsCount = 38, TextMessagesCount = 1 },
        };

        var row = View(chat).Rows.Single();

        // Assert
        row.MyAverageMessageLength.Should().BeNull();
        row.TheirAverageMessageLength.Should().Be(38);
    }

    [Fact]
    public void BelowFloorCount_AndVisibleRows_RespectTheRankingFloor()
    {
        // Arrange
        var global = new GlobalAnalysisResult(
            [Chat("big", 50), Chat("tiny", 3)], new GlobalStatisticsOptions { MinMessagesPerChat = 10 });

        // Act
        var view = View(global);

        // Assert
        view.BelowFloorCount.Should().Be(1);
        view.VisibleRows(includeBelowFloor: false).Select(row => row.DialogId).Should().Equal("big");
        view.VisibleRows(includeBelowFloor: true).Select(row => row.DialogId).Should().Equal("big", "tiny");
    }

    [Fact]
    public void RankMetrics_ExposeEveryOfferedMetric_AndFallBackForUnknownKeys()
    {
        // Arrange & Act
        GlobalChatsView.RankMetrics.Select(metric => metric.Key)
            .Should().Contain(["messages", "chars", "media", "calls", "reactions", "balance"]);

        // Assert
        GlobalChatsView.RankMetricFor("unknown", isGroup: false).Should().BeSameAs(GlobalChatsView.RankMetrics[0]);
        GlobalChatsView.RankMetricFor(GlobalChatsView.DefaultRankMetricKey, isGroup: false).Key.Should().Be("messages");
        GlobalChatsView.RankMetricFor("balance", isGroup: false).Key.Should().Be("balance");
        GlobalChatsView.RankMetricFor("balance", isGroup: true).Key.Should().Be("messages", "Balance is not offered for groups");
    }

    [Fact]
    public void RankMetrics_OnlyMessagesLeaveTheirTableToTheChatComparison()
    {
        // Act & Assert
        GlobalChatsView.RankMetrics.Where(metric => !metric.ShowsTable).Select(metric => metric.Key)
            .Should().Equal("messages");
    }

    [Fact]
    public void RankMetricsFor_DropsBalanceAndCallTimeInTheGroupsScope_LikeTheTableColumns()
    {
        // Act & Assert
        GlobalChatsView.RankMetricsFor(isGroup: true).Select(metric => metric.Key)
            .Should().Equal("messages", "chars", "media", "reactions");
        GlobalChatsView.RankMetricsFor(isGroup: false).Should().BeSameAs(GlobalChatsView.RankMetrics);
    }

    [Fact]
    public void RankMetricsFor_DropsCallTime_WhereTheSourceKeepsNoCallDurations()
    {
        // Act & Assert
        GlobalChatsView.RankMetricsFor(isGroup: false, SourceData.All & ~SourceData.CallDurations).Select(metric => metric.Key)
            .Should().NotContain("calls").And.Contain("balance");
        GlobalChatsView.RankMetricFor("calls", isGroup: false, SourceData.All & ~SourceData.CallDurations).Key.Should().Be("messages");
    }

    [Fact]
    public void OnlyCallTime_IsRankedInBarsOfTime_AsItsTableWritesIt()
    {
        // Act
        var timed = GlobalChatsView.RankMetrics.Where(metric => metric.BarValueUnit != BarValueUnit.Number);

        // Assert
        timed.Should().ContainSingle().Which.Should().Match<ChatRankMetric>(metric =>
            metric.Key == "calls" && metric.BarValueUnit == BarValueUnit.Seconds && metric.BarValueAxisTitle == "Call time");
    }

    [Fact]
    public void CallTime_OfAChatWhoseAnsweredCallsKeptNoLength_IsUnknown_NotZero()
    {
        // Arrange
        var untimed = Chat("untimed", 100) with
        {
            All = new ChatSummarySide { MessagesCount = 100, AudioCallsCount = 2, CompletedCallsCount = 1 },
        };
        var timed = Chat("timed", 50) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 50,
                AudioCallsCount = 1,
                CompletedCallsCount = 1,
                TimedCallsCount = 1,
                AudioCallsDurationSeconds = 600,
            },
        };
        var silent = Chat("silent", 20);

        // Act
        var rows = View(untimed, timed, silent).Rows;

        // Assert
        rows.Single(row => row.DialogId == "untimed").CallSeconds.Should().BeNull();
        rows.Single(row => row.DialogId == "timed").CallSeconds.Should().Be(600);
        rows.Single(row => row.DialogId == "silent").CallSeconds.Should().Be(0);
    }

    [Fact]
    public void RankMetric_RanksByTheChosenMetric_NotJustMessages()
    {
        // Arrange & Act
        var a = Chat("a", 100) with { All = new ChatSummarySide { MessagesCount = 100, CharsCount = 100 } };
        var b = Chat("b", 50) with { All = new ChatSummarySide { MessagesCount = 50, CharsCount = 5000 } };
        var result = Summaries.Result(a, b);
        var presentation = new GlobalPresentationContext(result);
        var metric = GlobalChatsView.RankMetricFor("chars", isGroup: false);

        var breakdown = presentation.BuildChatBreakdown(metric.Key, metric.Metric, metric.Columns, topK: 10);

        // Assert
        breakdown.NamedRows.Select(row => row.Name).Should().Equal("Chat b", "Chat a");
    }

    [Fact]
    public void Rows_AGroupTheOwnerNeverWroteIn_HasAShareOfZero()
    {
        // Arrange & Act
        var view = View(Chat("g", 100, DialogKind.Group) with { Owner = new ChatSummarySide() });

        // Assert
        view.Rows.Should().ContainSingle().Which.MyMessagesSharePercentage.Should().Be(0);
    }

    [Fact]
    public void Rows_CarryGroupOnlyColumns_OnlyForGroupSummaries()
    {
        // Arrange
        var group = Chat("g", 100, DialogKind.Group) with
        {
            ParticipantsCount = 7,
            OwnerMessagesRank = 2,
            GroupGini = 0.42,
        };
        var priv = Chat("p", 80);

        var view = View(group, priv);
        var groupRow = view.Rows.Single(row => row.DialogId == "g");

        // Act
        var privateRow = view.Rows.Single(row => row.DialogId == "p");

        // Assert
        groupRow.ParticipantsCount.Should().Be(7);
        groupRow.OwnerMessagesRank.Should().Be(2);
        groupRow.GroupGini.Should().Be(0.42);

        privateRow.ParticipantsCount.Should().BeNull();
        privateRow.OwnerMessagesRank.Should().BeNull();
        privateRow.GroupGini.Should().BeNull();
    }

    [Fact]
    public void Rows_KeepKindsSeparate_WhenTheSameRawIdExistsInBothNamespaces()
    {
        // Arrange & Act
        var view = View(Chat("42", 50, DialogKind.Group), Chat("42", 30));

        // Assert
        view.Rows.Select(row => row.ChatKey).Should().Equal(
            $"{(int)DialogKind.Group}:42", $"{(int)DialogKind.Private}:42");
        view.Rows.Select(row => row.ChatKey).Distinct().Should().HaveCount(2);
    }

    [Fact]
    public void LifespanPoints_OnePerChatWithMessages_CarryingVolumeAndRecency()
    {
        // Arrange & Act
        var active = Summaries.LastActiveOn(Chat("active", 20), new DateTime(2024, 12, 31));
        var dormant = Summaries.LastActiveOn(Chat("dormant", 5), new DateTime(2024, 1, 1));
        var silent = Chat("silent", 0);

        var view = View(active, dormant, silent);

        // Assert
        view.LifespanPoints.Select(point => point.Name).Should().BeEquivalentTo("Chat active", "Chat dormant");
        var activePoint = view.LifespanPoints.Single(point => point.Name == "Chat active");
        activePoint.MessagesCount.Should().Be(20);
        activePoint.Recency.Should().Be(RecencyClass.Active);
        view.LifespanPoints.Single(point => point.Name == "Chat dormant").Recency.Should().Be(RecencyClass.Dormant);
    }

    private static ChatSummary ChatWithMonths(string dialogId, DateTime first, params (int Year, int Month, int Messages)[] months) =>
        Summaries.Chat(dialogId, months.Sum(month => month.Messages), first: first) with
        {
            Name = $"Chat {dialogId}",
            All = new ChatSummarySide
            {
                MessagesCount = months.Sum(month => month.Messages),
                MonthlyActivity = [.. months.Select(month => new ChatSummaryMonthlyActivity { Year = month.Year, Month = month.Month, MessagesCount = month.Messages })],
            },
        };

    private static readonly DayBoundary Midnight = new(0);

    [Fact]
    public void ActivityStrips_ReadTheStoredMonths_OnOneAxis_TheOldestChatOnTop()
    {
        // Arrange
        var view = View(
            ChatWithMonths("late", new DateTime(2024, 3, 9), (2024, 3, 40), (2024, 4, 60)),
            ChatWithMonths("early", new DateTime(2024, 1, 5), (2024, 1, 7), (2024, 4, 3)));

        // Act
        var strips = view.ActivityStrips(Midnight, mostChats: null);

        // Assert
        strips.Grouping.Should().Be(ActivityChartGrouping.Month);
        strips.Periods.Should().Equal("Jan 2024", "Feb 2024", "Mar 2024", "Apr 2024");
        strips.Rows.Select(row => row.Name).Should().Equal("Chat early", "Chat late");
        strips.Rows[0].Cells.Select(cell => cell.Count).Should().Equal(7, 0, 0, 3);
        strips.Rows[1].Cells.Select(cell => cell.Count).Should().Equal(0, 0, 40, 60);
    }

    [Fact]
    public void ActivityStrips_KeepOnlyTheBusiestChats_AndFitTheAxisToThem()
    {
        // Arrange
        var view = View(
            ChatWithMonths("old-and-quiet", new DateTime(2019, 1, 1), (2019, 1, 2)),
            ChatWithMonths("big", new DateTime(2024, 1, 1), (2024, 1, 50), (2024, 3, 50)),
            ChatWithMonths("mid", new DateTime(2024, 2, 1), (2024, 2, 30)));

        // Act
        var busiest = view.ActivityStrips(Midnight, mostChats: 2);
        var all = view.ActivityStrips(Midnight, mostChats: null);

        // Assert
        busiest.Rows.Select(row => row.Name).Should().Equal("Chat big", "Chat mid");
        busiest.Periods.Should().Equal("Jan 2024", "Feb 2024", "Mar 2024");
        all.Rows.Select(row => row.Name).Should().Equal("Chat old-and-quiet", "Chat big", "Chat mid");
        all.Periods.Should().HaveCount(63);
    }

    [Fact]
    public void ActivityStrips_NumberChatsThatShareAName()
    {
        // Arrange
        var view = View(
            ChatWithMonths("a", new DateTime(2024, 1, 1), (2024, 1, 9)) with { Name = "Alex" },
            ChatWithMonths("b", new DateTime(2024, 2, 1), (2024, 2, 5)) with { Name = "Alex" });

        // Act
        var strips = view.ActivityStrips(Midnight, mostChats: null);

        // Assert
        strips.Rows.Select(row => row.Name).Should().Equal("Alex", "Alex 2");
    }

    [Fact]
    public void ActivityStrips_NumberANamesakeAsTheChatsTableDoes_WhateverTheStripsShow()
    {
        // Arrange
        var view = View(
            ChatWithMonths("older", new DateTime(2024, 1, 1), (2024, 1, 5)) with { Name = "Alex" },
            ChatWithMonths("busier", new DateTime(2024, 2, 1), (2024, 2, 9)) with { Name = "Alex" });

        // Act
        var strips = view.ActivityStrips(Midnight, mostChats: null);

        // Assert
        view.Rows.Select(row => (row.DialogId, row.Name)).Should().Equal(("busier", "Alex"), ("older", "Alex 2"));
        strips.Rows.Select(row => row.Name).Should().Equal("Alex 2", "Alex");
    }

    [Fact]
    public void ActivityStrips_PastTheMonthColumns_AddMonthsUpByQuarter()
    {
        // Arrange
        var view = View(ChatWithMonths("long", new DateTime(2000, 2, 1), (2000, 2, 1), (2000, 3, 2), (2000, 4, 4), (2021, 1, 8)));

        // Act
        var strips = view.ActivityStrips(Midnight, mostChats: null);

        // Assert
        strips.Grouping.Should().Be(ActivityChartGrouping.Quarter);
        strips.Rows[0].Cells.Take(2).Select(cell => cell.Count).Should().Equal(3, 4);
        strips.Rows[0].Cells[^1].Count.Should().Be(8);
        strips.Rows[0].Cells.Should().HaveCount(85);
    }

    [Fact]
    public void ActivityStrips_WithoutStoredMonths_HaveNothingToDraw()
    {
        // Act
        var strips = View(Chat("no-months", 20)).ActivityStrips(Midnight, mostChats: null);

        // Assert
        strips.HasEnoughPeriods.Should().BeFalse();
    }
}
