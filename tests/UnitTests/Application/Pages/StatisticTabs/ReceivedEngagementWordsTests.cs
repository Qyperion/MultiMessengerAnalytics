using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class ReceivedEngagementWordsTests
{
    private static readonly DateOnly Today = new(2026, 10, 28);
    private static readonly ShownPeriod AllTime = ShownPeriod.AllTimeAsOf(Today);

    private static readonly ReceivedEngagementWords Both = new(Replies: true, Reactions: true, AllTime);
    private static readonly ReceivedEngagementWords RepliesOnly = new(Replies: true, Reactions: false, AllTime);
    private static readonly ReceivedEngagementWords ReactionsOnly = new(Replies: false, Reactions: true, AllTime);

    [Fact]
    public void NoMemberReceived_NamesWhatTheSourceTells()
    {
        // Assert
        Both.NoMemberReceivedText.Should().Be("No member has received a reply or a reaction yet.");
        RepliesOnly.NoMemberReceivedText.Should().Be("No member has received a reply yet.");
        ReactionsOnly.NoMemberReceivedText.Should().Be("No member has received a reaction yet.");
    }

    [Fact]
    public void NoneOverTime_NamesWhatTheSourceTells()
    {
        // Assert
        Both.NoneOverTimeText.Should().Be("No replies or reactions yet — there is no received engagement to chart over time.");
        RepliesOnly.NoneOverTimeText.Should().Be("No replies yet — there is no received engagement to chart over time.");
        ReactionsOnly.NoneOverTimeText.Should().Be("No reactions yet — there is no received engagement to chart over time.");
    }

    [Fact]
    public void InAPeriod_TheEmptyTextsNameIt_AndSayNothingOfTheWholeHistory()
    {
        // Arrange
        var words = Both with { Period = new ShownPeriod(AnalysisPeriod.OfYear(2024), Today) };

        // Assert
        words.NoMemberReceivedText.Should().Be("No member received a reply or a reaction in 2024.");
        words.NoneOverTimeText.Should().Be("No replies or reactions in 2024 — there is no received engagement to chart over time.");
    }

    [Fact]
    public void RankingCaptions_NameWhatTheRankCounts()
    {
        // Assert
        Both.RankedByCaption.Should().Be("Ranked by received engagement (reactions + replies).");
        RepliesOnly.RankedByCaption.Should().Be("Ranked by replies received.");
        ReactionsOnly.RankedByCaption.Should().Be("Ranked by reactions received.");
        Both.PerHundredMessagesHint(20).Should().Be("Reactions and replies received per 100 messages sent, from 20 messages sent.");
        RepliesOnly.PerHundredMessagesHint(20).Should().Be("Replies received per 100 messages sent, from 20 messages sent.");
        ReactionsOnly.PerHundredMessagesHint(20).Should().Be("Reactions received per 100 messages sent, from 20 messages sent.");
    }

    [Fact]
    public void DrawnMembersCaption_DatesReactionsAtTheirMessage_WheneverItCountsThem()
    {
        // Assert
        Both.DrawnMembersCaption(leavesMembersOut: true).Should().Be(
            "Top members by total received engagement (replies + reactions); the quieter tail is not shown. Reactions are dated " +
            "at the message they sit on, replies at the reply — a reaction carries no timestamp of its own.");
        RepliesOnly.DrawnMembersCaption(leavesMembersOut: true).Should().Be("Top members by replies received; the quieter tail is not shown.");
        ReactionsOnly.DrawnMembersCaption(leavesMembersOut: true).Should().Be(
            "Top members by reactions received; the quieter tail is not shown. Reactions are dated at the message they sit on — " +
            "a reaction carries no timestamp of its own.");
    }

    [Fact]
    public void DrawnMembersCaption_WithNobodyLeftOut_SpeaksOfEveryone()
    {
        // Assert
        Both.DrawnMembersCaption(leavesMembersOut: false).Should().StartWith(
            "Members by total received engagement (replies + reactions); everyone who received any is shown. Reactions are dated");
        RepliesOnly.DrawnMembersCaption(leavesMembersOut: false).Should().Be("Members by replies received; everyone who received any is shown.");
    }
}
