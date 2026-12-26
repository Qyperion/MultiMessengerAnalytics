using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class UsernameLabelTests
{
    [Theory]
    [InlineData("ann_handle", 0, 10)]
    [InlineData("@ann_handle", 0, 10)]
    [InlineData("@Handle", 4, 6)]
    public void Match_FindsAUsername_WrittenAsShownOrWithoutTheMark(string query, int start, int length)
    {
        // Act
        var match = UsernameLabel.Match("ann_handle", query);

        // Assert
        match.Should().Be(new TextMatch(start, length));
    }

    [Theory]
    [InlineData("ann_handle", "@")]
    [InlineData("ann_handle", "@bo")]
    [InlineData("", "@ann")]
    [InlineData(null, "ann")]
    public void Match_FindsNothing_ForTheMarkAlone_AnotherUsername_OrNone(string? username, string query)
    {
        // Act
        var match = UsernameLabel.Match(username, query);

        // Assert
        match.Should().BeNull();
    }
}
