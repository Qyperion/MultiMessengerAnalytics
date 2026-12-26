using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class PollOptionBarsTests
{
    private static Poll PollOf(int? totalVoters, params (string Text, int? Voters, bool Chosen)[] options) => new()
    {
        Question = "Tonight?",
        TotalVoters = totalVoters,
        Options = [.. options.Select(option => new PollOption { Text = option.Text, Voters = option.Voters, IsChosen = option.Chosen })],
    };

    [Fact]
    public void ABar_IsAsLongAsTheShareOfTheVotersBehindItsOption_AndMarksTheOwnersChoice()
    {
        // Arrange — four voters, a poll of several answers.
        var poll = PollOf(4, ("Yes", 3, true), ("Maybe", 2, false), ("No", 0, false));

        // Act
        var bars = PollOptionBars.Of(poll);

        // Assert
        bars.Should().Equal(
            new PollOptionBar("Yes", $"3 · {NumberFormat.Percent(0.75)}", "75%", IsOwnerChoice: true),
            new PollOptionBar("Maybe", $"2 · {NumberFormat.Percent(0.5)}", "50%", IsOwnerChoice: false),
            new PollOptionBar("No", $"0 · {NumberFormat.Percent(0)}", "0%", IsOwnerChoice: false));
    }

    [Fact]
    public void WithoutAVoter_TheCountStandsAlone_AndWithoutResultsThereIsADash()
    {
        // Act
        var unvoted = PollOptionBars.Of(PollOf(0, ("Yes", 0, false)));
        var withoutResults = PollOptionBars.Of(PollOf(null, ("Yes", null, false)));

        // Assert
        unvoted.Should().Equal(new PollOptionBar("Yes", "0", "0%", IsOwnerChoice: false));
        withoutResults.Should().Equal(new PollOptionBar("Yes", Placeholder.Missing, "0%", IsOwnerChoice: false));
    }

    [Fact]
    public void KindsOf_NamesWhatSetsThePollApart_AndNothingForAPlainOne()
    {
        // Arrange
        var plain = PollOf(1, ("Yes", 1, false));

        // Act & Assert
        PollOptionBars.KindsOf(plain).Should().BeEmpty();
        PollOptionBars.KindsOf(plain with { IsMultipleChoice = true, IsClosed = true }).Should().Be("multiple answers · closed");
        PollOptionBars.KindsOf(plain with { IsQuiz = true }).Should().Be("quiz");
    }
}
