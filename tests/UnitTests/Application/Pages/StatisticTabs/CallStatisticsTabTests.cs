using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class CallStatisticsTabTests
{
    [Fact]
    public void Private_WithCalls_ReportsHasAnyCalls()
    {
        // Act
        var stats = Analyses.Private();

        // Assert
        new CallsTab(stats).HasCalls.Should().BeTrue();
    }

    [Fact]
    public void WithoutCallKinds_TheAudioAndVideoRowsAreLeftOut_AndTheNoteSaysWhy()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var export = new CallsTab(stats, ProviderData.Calls | ProviderData.CallDurations);
        var live = new CallsTab(stats, ProviderSets.AllData);

        // Assert
        export.RowNames.Should().NotContain(["Audio calls", "Video calls", "Audio duration", "Video duration"]);
        export.RowNames.Should().Contain(["Completed", "Missed", "Total duration"]);
        export.Note.Should().Be(ProviderSets.NoteFor(ProviderData.CallKinds | ProviderData.DeclinedCalls));
        live.RowNames.Should().Contain(["Audio calls", "Video calls"]);
        live.Note.Should().BeNull();
    }

    [Fact]
    public void WithoutDeclinedCalls_TheDeclinedRowAndSliceAreLeftOut_AndMissedCallsAreJustMissed()
    {
        // Arrange
        var stats = PrivateWithCalls(
            new Call { Type = CallType.AudioCall, Duration = 300, DiscardReason = CallDiscardReason.Hangup },
            new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Missed });

        // Act
        var meta = new CallsTab(stats, ProviderSets.AllData & ~ProviderData.DeclinedCalls);
        var live = new CallsTab(stats, ProviderSets.AllData);

        // Assert
        meta.RowNames.Should().Contain("Missed").And.NotContain("Declined");
        meta.OutcomeSlices.Should().Equal("Completed", "Missed");
        meta.OutcomeColors.Should().Be(2);
        meta.MissedSeries.Should().Be("Missed");
        meta.MissedColor.Should().Be(CallOutcomeColors.Missed);
        meta.Note.Should().Be(ProviderSets.NoteFor(ProviderData.DeclinedCalls));
        live.RowNames.Should().Contain("Declined");
        live.OutcomeSlices.Should().Equal("Completed", "Missed", "Declined");
        live.OutcomeColors.Should().Be(3);
        live.MissedSeries.Should().Be("Missed or declined");
        live.MissedColor.Should().Be(CallOutcomeColors.MissedOrDeclined);
    }

    [Fact]
    public void WithoutCallDurations_EverythingBuiltOnLengthIsLeftOut_AndAnAnsweredCallStillCountsAsCompleted()
    {
        // Arrange
        var stats = PrivateWithCalls(
            new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Answered },
            new Call { Type = CallType.VideoCall, DiscardReason = CallDiscardReason.Missed });

        // Act
        var signal = new CallsTab(stats, ProviderSets.AllData & ~ProviderData.CallDurations);
        var live = new CallsTab(stats, ProviderSets.AllData);

        // Assert
        signal.RowNames.Should().NotContain(["Total duration", "Audio duration", "Video duration", "Average duration", "Longest call", "Shortest call"]);
        signal.RowNames.Should().Contain(["Total calls", "Completed", "Missed", "Missed rate"]);
        signal.CompletedHint.Should().Be("Calls the callee answered.");
        signal.OutcomeValues.Should().Equal(1, 1, 0);
        signal.ShowsDurations.Should().BeFalse();
        signal.MapNote.Should().NotContain("bigger the mark").And.Contain("call after midnight");
        signal.Note.Should().Be(ProviderSets.NoteFor(ProviderData.CallDurations));
        live.RowNames.Should().Contain(["Total duration", "Longest call"]);
        live.CompletedHint.Should().Be("Calls that connected; the duration rows count only those whose length is known.");
        live.ShowsDurations.Should().BeTrue();
        live.MapNote.Should().Contain("The bigger the mark, the longer the call. A call after midnight");
        live.Note.Should().BeNull();
    }

    [Fact]
    public void WhereADayStartsAtMidnight_TheCallMapNoteLeavesTheEveningOut()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var note = new CallsTab(new DialogAnalysisResult(
            "p", "Conversation", [.. stats.Messages], [.. stats.Users],
            new StatisticsConfiguration { DayBoundary = DayBoundary.Midnight }, DialogKind.Private)).MapNote;

        // Assert
        note.Should().EndWith("The bigger the mark, the longer the call. Click a call to read the conversation around it.");
    }

    [Fact]
    public void ASideWhoseAnsweredCallsKeptNoLength_ReadsADashInEveryDurationRow_AndHasNoRatio()
    {
        // Arrange
        var stats = PrivateWithCalls(
            new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Answered },
            new Call { Type = CallType.AudioCall, Duration = 300, DiscardReason = CallDiscardReason.Hangup });

        // Act
        var tab = new CallsTab(stats);

        // Assert
        string[] durationRows = ["Total duration", "Audio duration", "Video duration", "Average duration", "Longest call", "Shortest call"];
        durationRows.Select(row => tab.Cell(row, "a")).Should().OnlyContain(cell => cell == "—");
        durationRows.Select(row => tab.Magnitude(row, "a")).Should().OnlyContain(magnitude => magnitude == null);
        tab.Cell("Completed", "a").Should().Be("1");
        tab.Cell("Average duration", "b").Should().Be("5m");
        tab.Cell("Shortest call", null).Should().Be("5m");
        tab.Cell("Video duration", "b").Should().Be("0s");
        tab.HasDurations.Should().BeTrue();
    }

    [Fact]
    public void ASideThatNeverCalled_HasNoMissedRateAndNoCallLengths_YetTalkedForNothing()
    {
        // Arrange
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", new DateTime(2024, 1, 5, 9, 0, 0)),
            new()
            {
                MessageId = "2", FromId = "u2", Date = new DateTime(2024, 1, 5, 10, 0, 0),
                Call = new Call { Type = CallType.AudioCall, Duration = 300, DiscardReason = CallDiscardReason.Hangup },
            },
        ];

        // Act
        var tab = new CallsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Assert
        string[] rowsWithoutABase = ["Missed rate", "Average duration", "Longest call", "Shortest call"];
        rowsWithoutABase.Select(row => tab.Cell(row, "u1")).Should().OnlyContain(cell => cell == "—");
        rowsWithoutABase.Select(row => tab.Magnitude(row, "u1")).Should().OnlyContain(magnitude => magnitude == null);
        tab.Cell("Missed rate", "u2").Should().Be("0%");
        tab.Cell("Average duration", "u2").Should().Be("5m");
        tab.Cell("Total calls", "u1").Should().Be("0");
        tab.Cell("Total duration", "u1").Should().Be("0s");
    }

    [Fact]
    public void DurationDistribution_WhereACompletedCallKeptNoLength_CountsCallsWithAKnownLength()
    {
        // Arrange
        var stats = PrivateWithCalls(
            new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Answered },
            new Call { Type = CallType.AudioCall, Duration = 300, DiscardReason = CallDiscardReason.Hangup });

        // Act
        var tab = new CallsTab(stats);

        // Assert
        tab.DurationAxisTitle.Should().Equal(["Calls with a known length"]);
    }

    [Fact]
    public void DurationDistribution_WhereEveryCompletedCallHasALength_CountsCompletedCalls()
    {
        // Arrange
        var stats = PrivateWithCalls(
            new Call { Type = CallType.AudioCall, Duration = 300, DiscardReason = CallDiscardReason.Hangup },
            new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Missed });

        // Act
        var tab = new CallsTab(stats);

        // Assert
        tab.DurationAxisTitle.Should().Equal(["Completed calls"]);
    }

    [Fact]
    public void CallsByMember_GiveAMemberWhoseAnsweredCallsKeptNoLength_ADash_AndSortItLast()
    {
        // Arrange
        var stats = GroupWithCalls(
            ("a", new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Answered }),
            ("b", new Call { Type = CallType.AudioCall, Duration = 300, DiscardReason = CallDiscardReason.Hangup }),
            ("c", new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Missed }));

        // Act
        var breakdown = new CallsTab(stats).ByMember;

        // Assert
        int duration = breakdown.ColumnTitles.ToList().IndexOf("Duration");
        breakdown.Rows.Single(row => row.UserId == "a").Cells[duration].Should().Be("—");
        breakdown.Rows.Single(row => row.UserId == "b").Cells[duration].Should().Be("5m");
        breakdown.Rows.Single(row => row.UserId == "c").Cells[duration].Should().Be("0s");
        GroupBreakdown.SortedBy(breakdown.Rows, duration, descending: false).Select(row => row.UserId).Should().Equal("c", "b", "a");
    }

    [Fact]
    public void GroupCallsByStarter_GiveAStarterWhoseGroupCallsKeptNoLength_ADash_AndSortItLastBothWays()
    {
        // Arrange
        var stats = GroupWithCalls(
            ("a", new Call { Type = CallType.GroupCall }),
            ("b", new Call { Type = CallType.GroupCall, Duration = 1260 }));

        // Act
        var breakdown = new CallsTab(stats).GroupCallsByStarter;

        // Assert
        int duration = breakdown.ColumnTitles.ToList().IndexOf("Total duration");
        breakdown.Rows.Single(row => row.UserId == "a").Cells[duration].Should().Be("—");
        breakdown.Rows.Single(row => row.UserId == "b").Cells[duration].Should().Be("21m");
        GroupBreakdown.SortedBy(breakdown.Rows, duration, descending: true).Select(row => row.UserId).Should().Equal("b", "a");
        GroupBreakdown.SortedBy(breakdown.Rows, duration, descending: false).Select(row => row.UserId).Should().Equal("b", "a");
    }

    [Fact]
    public void GroupWithoutCallDurations_CountsGroupCalls_WithoutTheirLength()
    {
        // Arrange
        var stats = GroupWithGroupCall(durationSeconds: 600);

        // Act
        var signal = new CallsTab(stats, ProviderSets.AllData & ~ProviderData.CallDurations);
        var live = new CallsTab(stats, ProviderSets.AllData);

        // Assert
        signal.GroupCallsCaption.Should().Be("1 group call");
        signal.GroupCallColumns.Should().Equal("Group calls");
        live.GroupCallsCaption.Should().StartWith("1 group call · 10m");
        live.GroupCallColumns.Should().Equal("Group calls", "Total duration");
    }

    [Fact]
    public void Private_WithoutCalls_CollapsesToEmptyState()
    {
        // Arrange & Act
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");

        // Assert
        new CallsTab(stats).HasCalls.Should().BeFalse();
    }

    [Fact]
    public void Group_WithoutCalls_CollapsesToEmptyState()
    {
        // Arrange & Act
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Group, "a", "b", "c");

        // Assert
        new CallsTab(stats).HasCalls.Should().BeFalse();
    }

    [Fact]
    public void Group_WithCalls_ReportsHasAnyCalls()
    {
        // Act
        var stats = Analyses.Group(6);

        // Assert
        new CallsTab(stats).HasCalls.Should().BeTrue();
    }

    [Fact]
    public void CallTypeShares_ListOnlyThePresentTypes_AndSumToAllCalls()
    {
        // Arrange
        var stats = Analyses.Private();
        var calls = stats.UsersStatistics.First(user => user.User is null).CallStatistics;

        // Act
        var shares = new CallsTab(stats).TypeShares;

        // Assert
        shares.Should().NotBeEmpty().And.OnlyContain(share => share.Count > 0);
        shares.Sum(share => share.Count).Should().Be(calls.TotalCallsCount);
        shares.Sum(share => share.Percent).Should().BeApproximately(100, 0.001);
        shares.Select(share => share.Color).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void GroupCallsSummary_WithOneGroupCall_NamesItInTheSingular()
    {
        // Arrange
        var stats = GroupWithGroupCall(durationSeconds: 600);

        // Act
        var summary = new CallsTab(stats).GroupCallsCaption;

        // Assert
        summary.Should().StartWith("1 group call · ");
    }

    [Fact]
    public void GroupCallsSummary_NamesTheCallsLeftOpenAndThoseWithNoEnd_OutsideTheTotal()
    {
        // Arrange
        var stats = GroupWithCalls(
            ("a", new Call { Type = CallType.GroupCallStart }),
            ("a", new Call { Type = CallType.GroupCall, Duration = 600 }),
            ("b", new Call { Type = CallType.GroupCallStart }),
            ("b", new Call { Type = CallType.GroupCall, Duration = 3 * 86_400 }),
            ("c", new Call { Type = CallType.GroupCallStart }));

        // Act
        var summary = new CallsTab(stats).GroupCallsCaption;

        // Assert
        summary.Should().Be(
            "3 group calls · 10m total · 10m average · 1 left open for over a day, out of the total and average · " +
            "1 with no end in this chat");
        stats.UsersStatistics.Single(user => user.User?.Id == "c").CallStatistics.GroupCallsCount.Should().Be(1);
    }

    [Fact]
    public void CallsOverTime_CountsADeclinedCallWithTheMissedOnes_AndAddsUpToEveryCall()
    {
        // Arrange
        var stats = PrivateWithCalls(
            new Call { Type = CallType.AudioCall, Duration = 300, DiscardReason = CallDiscardReason.Hangup },
            new Call { Type = CallType.VideoCall, DiscardReason = CallDiscardReason.Missed },
            new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Busy });
        var calls = stats.UsersStatistics.First(user => user.User is null).CallStatistics;

        // Act
        var timeline = new CallsTab(stats).Timeline;

        // Assert
        var month = timeline.Should().ContainSingle().Subject;
        month.AudioCount.Should().Be(1);
        month.VideoCount.Should().Be(0);
        month.MissedOrDeclinedCount.Should().Be(2);
        (month.AudioCount + month.VideoCount + month.MissedOrDeclinedCount).Should().Be(calls.TotalCallsCount);
    }

    private static DialogAnalysisResult GroupWithGroupCall(int durationSeconds)
    {
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Group, "a", "b", "c");
        return new DialogAnalysisResult("g", "Conversation",
            [.. stats.Messages, new Message
            {
                MessageId = "99",
                FromId = "a",
                Date = new DateTime(2024, 1, 1, 10, 0, 0, DateTimeKind.Utc),
                Call = new Call { Type = CallType.GroupCall, Duration = durationSeconds },
            }],
            stats.Users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private static DialogAnalysisResult PrivateWithCalls(params Call[] calls)
    {
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");
        var callMessages = calls.Select((call, index) => new Message
        {
            MessageId = (100 + index).ToString(CultureInfo.InvariantCulture),
            FromId = index % 2 == 0 ? "a" : "b",
            Date = new DateTime(2024, 1, 2 + index, 10, 0, 0, DateTimeKind.Utc),
            Call = call,
        });

        return new DialogAnalysisResult("p", "Conversation", [.. stats.Messages, .. callMessages], stats.Users,
            new StatisticsConfiguration(), DialogKind.Private);
    }

    private static DialogAnalysisResult GroupWithCalls(params (string From, Call Call)[] calls)
    {
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Group, "a", "b", "c");
        var callMessages = calls.Select((call, index) => new Message
        {
            MessageId = (100 + index).ToString(CultureInfo.InvariantCulture),
            FromId = call.From,
            Date = new DateTime(2024, 1, 2 + index, 10, 0, 0, DateTimeKind.Utc),
            Call = call.Call,
        });

        return new DialogAnalysisResult("g", "Conversation", [.. stats.Messages, .. callMessages], stats.Users,
            new StatisticsConfiguration(), DialogKind.Group);
    }

    [Fact]
    public void DurationDistribution_NamesTheSumOverEachStack_UnlikeTheMonthlyStacks()
    {
        // Act
        var tab = new CallsTab(Analyses.Private());

        // Assert
        tab.DurationTotals.Enabled.Should().BeTrue();
        tab.TimelineTotals.Should().BeNull("over a period axis the sums would run into one another");
    }

    [Fact]
    public void OutcomeDonut_NamesTheCallsItsSlicesAddUpTo() =>
        new CallsTab(Analyses.Private()).OutcomeCenter.Total.Label.Should().Be("Calls");

    [Fact]
    public void GroupCallInvites_ListWhoInvited_AndKeepTheTabFromLookingEmpty()
    {
        // Arrange
        var start = new DateTime(2024, 3, 1, 9, 0, 0);
        var users = TestUsers.AliceBobCara();
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", start),
            TestMessages.Text("2", "u2", start.AddMinutes(1)),
            Invite("3", start.AddDays(1), "u2"),
            Invite("4", start.AddDays(5), "u2"),
            Invite("5", start.AddDays(2), "u1"),
        ];
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = new CallsTab(stats);

        // Assert
        tab.HasCalls.Should().BeFalse();
        tab.ShowsAnything.Should().BeTrue();
        new CallsTab(stats, ProviderData.Calls).Note.Should().BeNull("there is no call whose kind or length is missing");
        tab.InvitesNote.Should().Be("3 invites to a running group call in this chat, by who sent them.");
        tab.Inviters.Should().Equal(
            new CallStatisticsTabComponent.GroupCallInviterRow("u2", "Bob B", 2, DateFormat.Day(start.AddDays(1).Date), DateFormat.Day(start.AddDays(5).Date)),
            new CallStatisticsTabComponent.GroupCallInviterRow("u1", "Alice A", 1, DateFormat.Day(start.AddDays(2).Date), DateFormat.Day(start.AddDays(2).Date)));
    }

    [Fact]
    public void GroupCallInvites_ListEveryoneWhoInvited_PastTheRowsTheTableShowsAtFirst()
    {
        // Arrange
        int inviters = StatisticsDisplayConstants.Tables.LongTableShownRows + 2;
        var start = new DateTime(2024, 3, 1, 9, 0, 0);
        Message[] messages =
        [
            TestMessages.Text("text", "u1", start),
            .. Enumerable.Range(0, inviters).Select(index => Invite($"{index}", start.AddHours(index), $"member{index}")),
        ];
        var stats = new DialogAnalysisResult("g", "Group", messages, TestUsers.AliceBobCara(), new StatisticsConfiguration(), DialogKind.Group);

        // Act & Assert
        new CallsTab(stats).Inviters.Should().HaveCount(inviters);
    }

    [Fact]
    public void GroupCallInvites_OfAMemberWhoNeverWrote_AreByTheirRosterName()
    {
        // Arrange
        var start = new DateTime(2024, 3, 1, 9, 0, 0);
        Message[] messages = [TestMessages.Text("1", "u1", start), Invite("2", start.AddDays(1), "vera")];
        var stats = new DialogAnalysisResult("g", "Group", messages, TestUsers.AliceBobCara(), new StatisticsConfiguration(), DialogKind.Group);
        var tab = new CallsTab(stats);

        // Act
        tab.UseRoster(new DtoUser { Id = "vera", FirstName = "Vera", LastName = "Stone" });

        // Assert
        tab.Inviters.Should().ContainSingle().Which.Name.Should().Be("Vera Stone");
    }

    private static Message Invite(string id, DateTime date, string inviter) => new()
    {
        MessageId = id,
        Date = date,
        ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.GroupCallInvite, ActorUserId = inviter },
    };

    private sealed class CallsTab : CallStatisticsTabComponent
    {
        public CallsTab(DialogAnalysisResult stats, ProviderData? data = null)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
            if (data is not { } provided)
                return;

            Statistics = stats.ToldOnly(provided);
            AppState = ProviderAppState.Telling(provided);
        }

        public void UseRoster(params DtoUser[] users) =>
            AppState.Residency.PublishStatistics(Statistics.TargetDialogId, Statistics, new DtoChatRoster { Users = users });

        public IReadOnlyList<string> RowNames => [.. TableStats.Select(stat => stat.StatName)];

        public string? Note => CallsNote;

        public IReadOnlyList<string> OutcomeSlices => [.. CallOutcomeViewModels.Select(outcome => outcome.Name)];

        public int OutcomeColors => OutcomeDonutOptions.Colors.Count;

        public string MissedSeries => MissedSeriesName;

        public string MissedColor => TimelineChartOptions.Colors[^1];

        public ApexCharts.DonutLabels OutcomeCenter => OutcomeDonutOptions.PlotOptions.Pie.Donut.Labels;

        public ApexCharts.BarTotalDataLabels DurationTotals => DurationDistributionOptions.PlotOptions.Bar.DataLabels.Total;

        public IEnumerable<string> DurationAxisTitle => DurationDistributionOptions.Yaxis[0].Title.Text;

        public ApexCharts.BarTotalDataLabels? TimelineTotals => TimelineChartOptions.PlotOptions?.Bar?.DataLabels?.Total;

        public bool HasCalls => HasAnyCalls;

        public bool ShowsAnything => HasCallsOrInvites;

        public string InvitesNote => GroupCallInvitesNote;

        public IReadOnlyList<GroupCallInviterRow> Inviters => GroupCallInviterRows;

        public IReadOnlyList<CallTypeShare> TypeShares => CallTypeShares;

        public string GroupCallsCaption => GroupCallsSummary;

        public IReadOnlyList<string> GroupCallColumns => GroupCallsBreakdown.ColumnTitles;

        public GroupBreakdown ByMember => CallsBreakdown;

        public GroupBreakdown GroupCallsByStarter => GroupCallsBreakdown;

        public bool HasDurations => HasTimedCalls;

        /// <param name="memberId">Null for the whole chat's column.</param>
        public string Cell(string row, string? memberId) => Row(row).ValueFunc(Scope(memberId));

        public double? Magnitude(string row, string? memberId) => Row(row).Magnitude?.Invoke(Scope(memberId));

        private TableStatItem Row(string name) => TableStats.Single(stat => stat.StatName == name);

        private UserMessagesStatistics Scope(string? memberId) =>
            Statistics.UsersStatistics.Single(user => user.User?.Id == memberId);

        public string? CompletedHint => TableStats.Single(stat => stat.StatName == "Completed").Tooltip;

        public IReadOnlyList<int> OutcomeValues => [.. CallOutcomeViewModels.Select(outcome => outcome.Value)];

        public bool ShowsDurations => ShowsDurationDistribution;

        public string MapNote => CallMapNote;

        public IReadOnlyList<CallsTimelineViewModel> Timeline => CallsTimelineViewModels;
    }
}
