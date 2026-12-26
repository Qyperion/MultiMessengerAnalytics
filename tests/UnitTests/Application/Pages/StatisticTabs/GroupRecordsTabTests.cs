using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class GroupRecordsTabTests
{
    [Fact]
    public void RichGroup_RendersRecordCards()
    {
        // Arrange & Act
        var tab = new Tab(Analyses.Group(14, mentions: true));

        // Assert
        tab.BiggestSession.Value.Should().EndWith("speakers");
        tab.BiggestSession.Caption.Should().NotBeNullOrWhiteSpace();
        tab.LongestThread.Value.Should().EndWith("messages");
        tab.LongestThread.Caption.Should().Contain("people");
    }

    [Fact]
    public void SparseGroup_RendersDashForAbsentRecords_WithoutHidingCards()
    {
        // Arrange
        var date = new DateTime(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);
        var users = new List<User>
        {
            new() { Id = "a", FirstName = "Ann" },
            new() { Id = "b", FirstName = "Bob" },
        };
        var messages = new List<Message>
        {
            Msg("m1", "a", date),
            Msg("m2", "b", date.AddMinutes(1)),
            Msg("m3", "a", date.AddMinutes(2)),
        };

        // Act
        var tab = new Tab(new DialogAnalysisResult("d", "Sparse", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        tab.FastestReplier.Should().Be(KpiText.Missing);
        tab.MostMentioned.Should().Be(KpiText.Missing);
        tab.LongestThread.Should().Be(KpiText.Missing);
    }

    [Fact]
    public void EarlyBirdAndNightOwl_AreLeftOut_WhenEveryAverageFallsInTheDaytime()
    {
        // Arrange
        using var _ = CultureScope.Invariant();
        var daytime = new Tab(BuildTimeOfDayGroup(earlyHour: 12, lateHour: 19));
        var earlyAndLate = new Tab(BuildTimeOfDayGroup(earlyHour: 6, lateHour: 23));

        // Assert
        daytime.EarlyBird.Should().BeNull();
        daytime.NightOwl.Should().BeNull();
        earlyAndLate.EarlyBird.Should().Be(new KpiText("Ann", "average 06:00"));
        earlyAndLate.NightOwl.Should().Be(new KpiText("Bob", "average 23:00"));
    }

    [Fact]
    public void EarlyBirdAndNightOwl_TellTheirTimesInTheRegionalFormat()
    {
        // Arrange
        using var _ = CultureScope.Use("en-US");

        // Act
        var tab = new Tab(BuildTimeOfDayGroup(earlyHour: 6, lateHour: 23));

        // Assert
        tab.EarlyBird!.Value.Caption.Should().MatchRegex(@"^average 6:00\sAM$");
        tab.NightOwl!.Value.Caption.Should().MatchRegex(@"^average 11:00\sPM$");
    }

    [Fact]
    public void MostRepliedAndLongestThread_LinkToTheirMessages_OnlyWithAHandler()
    {
        // Arrange — "root" heads a three-message thread and draws replies from two other members.
        var date = new DateTime(2025, 1, 6, 9, 0, 0);
        var users = new List<User>
        {
            new() { Id = "a", FirstName = "Ann" },
            new() { Id = "b", FirstName = "Bob" },
            new() { Id = "c", FirstName = "Cid" },
        };
        var messages = new List<Message>
        {
            Msg("root", "a", date),
            Msg("r1", "b", date.AddMinutes(1), replyTo: "root"),
            Msg("r2", "c", date.AddMinutes(2), replyTo: "root"),
        };
        var statistics = new DialogAnalysisResult("d", "Thread", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var linked = new Tab(statistics, linked: true);
        var unlinked = new Tab(statistics);

        // Assert
        linked.MostRepliedTarget!.MessageId.Should().Be("root");
        linked.MostRepliedTarget.Title.Should().Be($"Most replied-to message · {ConversationLabels.Moment(date)}");
        linked.MostRepliedTarget.Alignment.Should().Be(ScrollAlignment.Center);
        linked.LongestThreadTarget!.MessageId.Should().Be("root");
        linked.LongestThreadTarget.Alignment.Should().Be(ScrollAlignment.Start);
        linked.MostRepliedLink.Should().NotBeNull();
        linked.LongestThreadLink.Should().NotBeNull();

        unlinked.MostRepliedLink.Should().BeNull();
        unlinked.LongestThreadLink.Should().BeNull();
    }

    [Fact]
    public void Records_WriteANamelessMemberAsNoNameAndItsId()
    {
        // Arrange — "a" has no name: it heads the thread and is the early bird.
        var date = new DateTime(2025, 1, 6, 9, 0, 0);
        var users = new List<User>
        {
            new() { Id = "a", FirstName = string.Empty, LastName = string.Empty },
            new() { Id = "b", FirstName = "Bob" },
            new() { Id = "c", FirstName = "Cid" },
        };
        var messages = new List<Message>
        {
            Msg("root", "a", date),
            Msg("r1", "b", date.AddMinutes(1), replyTo: "root"),
            Msg("r2", "c", date.AddMinutes(2), replyTo: "root"),
        };
        var thread = new Tab(new DialogAnalysisResult("d", "Thread", messages, users, new StatisticsConfiguration(), DialogKind.Group));
        var hours = new Tab(BuildTimeOfDayGroup(earlyHour: 6, lateHour: 23, users));

        // Act & Assert
        thread.MostReplied.Caption.Should().StartWith("by " + User.NamelessDisplayName("a") + " · ");
        thread.LongestThread.Caption.Should().Contain("started by " + User.NamelessDisplayName("a") + " · ");
        hours.EarlyBird!.Value.Value.Should().Be(User.NamelessDisplayName("a"));
    }

    [Fact]
    public void AbsentRecords_HaveNoLink()
    {
        // Arrange — nobody replies to anybody, so there is neither a most replied-to message nor a thread.
        var date = new DateTime(2025, 1, 6, 9, 0, 0);
        var users = new List<User> { new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" } };
        var messages = new List<Message> { Msg("m1", "a", date), Msg("m2", "b", date.AddMinutes(1)) };

        // Act
        var tab = new Tab(new DialogAnalysisResult("d", "Quiet", messages, users, new StatisticsConfiguration(), DialogKind.Group), linked: true);

        // Assert
        tab.MostRepliedTarget.Should().BeNull();
        tab.MostRepliedLink.Should().BeNull();
        tab.LongestThreadTarget.Should().BeNull();
        tab.LongestThreadLink.Should().BeNull();
    }

    private static DialogAnalysisResult BuildTimeOfDayGroup(int earlyHour, int lateHour, List<User>? users = null)
    {
        users ??= [new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" }];
        var messages = new List<Message>();
        var day = new DateTime(2025, 1, 6);
        for (int i = 0; i < 30; i++)
        {
            messages.Add(Msg($"a{i}", "a", day.AddDays(i).AddHours(earlyHour)));
            messages.Add(Msg($"b{i}", "b", day.AddDays(i).AddHours(lateHour)));
        }

        return new DialogAnalysisResult("d", "Hours", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private static Message Msg(string id, string from, DateTime date, string? replyTo = null) =>
        TestMessages.Text(id, from, date, "a short ordinary sentence", replyTo);

    private sealed class Tab : GroupRecordsTabComponent
    {
        public Tab(DialogAnalysisResult stats, bool linked = false)
        {
            Statistics = stats;
            if (linked)
                OnShowContext = EventCallback.Factory.Create<ConversationTarget>(this, () => { });
        }

        public new KpiText FastestReplier => base.FastestReplier;
        public new KpiText MostMentioned => base.MostMentioned;
        public new KpiText BiggestSession => base.BiggestSession;
        public new KpiText? EarlyBird => base.EarlyBird;
        public new KpiText? NightOwl => base.NightOwl;
        public new KpiText MostReplied => base.MostReplied;
        public new KpiText LongestThread => base.LongestThread;
        public new ConversationTarget? MostRepliedTarget => base.MostRepliedTarget;
        public new ConversationTarget? LongestThreadTarget => base.LongestThreadTarget;
        public new RenderFragment? MostRepliedLink => base.MostRepliedLink;
        public new RenderFragment? LongestThreadLink => base.LongestThreadLink;
    }
}
