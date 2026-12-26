using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class MemberSearchSummaryTests
{
    [Fact]
    public void Of_AFoundMember_GivesTheLeaderboardPlaceMessagesAndProfile()
    {
        // Arrange
        var group = Analyses.Group(8);
        var third = new GroupPresentationContext(group).RankedMembers("third", member => member)[2];
        var thirdId = GroupPresentationContext.ResolveMemberId(third.Statistics);
        var links = new MemberProfileLinks("g", AnalysisPeriod.AllTime, [thirdId], _ => { });

        // Act
        var summary = MemberSearchSummary.Of(group, AnalysisPeriod.AllTime, thirdId, links);

        // Assert
        summary.Should().Be(new MemberSearchSummary(
            $"#3 · {NumberFormat.Quantity(third.Messages, "message")}", links.UrlFor(thirdId)));
    }

    [Fact]
    public void Of_AMemberSilentInThePeriod_SaysSoWithoutAProfileLink()
    {
        // Arrange
        var period = AnalysisPeriod.OfYear(2018);

        // Act
        var summary = MemberSearchSummary.Of(Analyses.Group(4), period, "not-in-this-period", profileLinks: null);

        // Assert
        summary.Should().Be(new MemberSearchSummary($"No messages in {period.InSentence}", null));
    }

    [Fact]
    public void Of_NoMemberPicked_GivesNothing()
    {
        // Act & Assert
        MemberSearchSummary.Of(Analyses.Group(4), AnalysisPeriod.AllTime, memberId: null, profileLinks: null).Should().BeNull();
    }
}
