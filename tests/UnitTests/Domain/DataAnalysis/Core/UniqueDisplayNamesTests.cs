using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class UniqueDisplayNamesTests
{
    [Fact]
    public void Claim_NumbersEveryLaterHolderOfAName()
    {
        // Arrange
        var names = new UniqueDisplayNames();

        // Act
        var claimed = new[] { "m", "Bob", "m", "m" }.Select(names.Claim).ToList();

        // Assert
        claimed.Should().Equal("m", "Bob", "m 2", "m 3");
    }

    [Fact]
    public void Claim_SkipsANumberAnotherParticipantAlreadyGoesBy()
    {
        // Arrange
        var names = new UniqueDisplayNames();

        // Act
        var claimed = new[] { "m 2", "m", "m" }.Select(names.Claim).ToList();

        // Assert
        claimed.Should().Equal("m 2", "m", "m 3");
    }

    [Theory]
    [InlineData("Alex 2", "Alex", true)]
    [InlineData("Alex Kerr 12", "Alex Kerr", true)]
    [InlineData("Alex", "Alex", false)]
    [InlineData("Alex Kerr", "Alex", false)]
    [InlineData("Alexa 2", "Alex", false)]
    public void IsNumbered_TellsANumberedNameFromAnotherOne(string claimed, string name, bool expected) =>
        UniqueDisplayNames.IsNumbered(claimed, name).Should().Be(expected);
}
