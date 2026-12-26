using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

public class RenderedTabTests
{
    private static readonly Func<SourceData, bool> TellsAll = _ => true;

    [Fact]
    public void Problems_OfATabWithCardsAndText_AreNone()
    {
        // Arrange
        var tab = new RenderedTab("""<div class="ant-card-head-title">Reactions by emoji</div><div class="stat-note missing-data-note">Not told.</div><p>12 messages, ∞× as many</p>""");

        // Act
        var problems = tab.Problems(TellsAll);

        // Assert
        problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("<p>Average NaN per day</p>", "“NaN”")]
    [InlineData("<p>Longest: Infinity days</p>", "“Infinity”")]
    [InlineData("<p>Longest: ∞ days</p>", "“∞”")]
    [InlineData("<p>MultiMessengerAnalytics.Domain.Models.User</p>", "“MultiMessengerAnalytics.Domain”")]
    [InlineData("<p>System.Object</p>", "“System.Object”")]
    [InlineData("<p>12 List`1</p>", "“List`1”")]
    [InlineData("<p>{0} messages</p>", "“{0}”")]
    [InlineData("""<div style="width: NaN%">bar</div>""", "writes “=\"width: NaN%\"”")]
    [InlineData("<div> </div>", "renders no text")]
    public void Problems_NameWhatMayNeverBeShown(string markup, string problem)
    {
        // Act
        var problems = new RenderedTab(markup).Problems(TellsAll);

        // Assert
        problems.Should().ContainSingle().Which.Should().Contain(problem);
    }

    [Fact]
    public void Problems_OfTwoNotesOnMissingData_SayHowMany()
    {
        // Arrange
        var tab = new RenderedTab("""<div class="stat-note missing-data-note">No calls.</div><div class="stat-note missing-data-note">No edits.</div>""");

        // Act
        var problems = tab.Problems(TellsAll);

        // Assert
        problems.Should().Equal("shows 2 notes on missing data");
    }

    [Fact]
    public void Problems_OfABlockOfAKindTheSourceDoesNotTell_NameTheBlock()
    {
        // Arrange
        var tab = new RenderedTab("""<div class="ant-card-head-title"><span>Calls by month</span></div><p>3 calls</p>""");

        // Act
        var problems = tab.Problems(kind => kind != SourceData.Calls);

        // Assert
        problems.Should().Equal("shows the block “Calls by month” though the source tells no Calls");
    }
}
