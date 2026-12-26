using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class GroupInvitesTabTests
{
    [Fact]
    public void GroupWithInvites_RanksItsInviters_AndDatesEachInvitationByTheStatisticsDay()
    {
        // Arrange — Ann adds Bob and Cid, Cid adds Dan at 02:00 on 6 March: still 5 March while a day starts at 04:00.
        User[] users =
        [
            new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" },
            new() { Id = "c", FirstName = "Cid" }, new() { Id = "d", FirstName = "Dan" },
        ];
        var start = new DateTime(2024, 3, 4, 12, 0, 0);
        List<Message> messages = [.. users.Select((user, index) => TestMessages.Text($"{index + 1}", user.Id, start.AddDays(3).AddMinutes(index)))];
        ChatMember[] roster =
        [
            new("a", null, null, ChatMemberRank.Creator),
            new("b", start, "a", ChatMemberRank.Member),
            new("c", start.AddMinutes(5), "a", ChatMemberRank.Member),
            new("d", new DateTime(2024, 3, 6, 2, 0, 0), "c", ChatMemberRank.Member),
        ];

        // Act
        var tab = new TestTab(new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group, roster));

        // Assert
        tab.LongestChain.Should().Be(3);
        tab.Inviters.Select(row => (row.Rank, row.Name, row.InvitedCount)).Should().Equal((1, "Ann", 2), (2, "Cid", 1));
        tab.Invitations.Select(row => (row.InviteeName, row.InviterName, row.Joined)).Should().Equal(
            ("Bob", "Ann", new DateTime(2024, 3, 4)),
            ("Cid", "Ann", new DateTime(2024, 3, 4)),
            ("Dan", "Cid", new DateTime(2024, 3, 5)));
    }

    private sealed class TestTab : GroupInvitesTabComponent
    {
        public TestTab(DialogAnalysisResult statistics)
        {
            TestCircuit.Inject(this);
            Statistics = statistics;
            OnParametersSet();
        }

        public int LongestChain => LongestInviteChain;

        public IReadOnlyList<TopInviterRow> Inviters => TopInviters;

        public IReadOnlyList<InviteEdgeRow> Invitations => InviteEdges;
    }
}
