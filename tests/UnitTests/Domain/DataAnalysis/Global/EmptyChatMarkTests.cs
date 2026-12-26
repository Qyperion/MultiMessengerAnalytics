using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public sealed class EmptyChatMarkTests
{
    private const string Kyiv = "Europe/Kyiv";
    private const string Tokyo = "Asia/Tokyo";
    private static readonly DateTime LastDate = new(2025, 3, 3, 10, 0, 0);

    [Theory]
    [InlineData("3", 0, "stamp", true)]
    [InlineData(null, 0, null, true)]
    [InlineData("4", 0, "stamp", false)]
    [InlineData("3", 1, "stamp", false)]
    [InlineData("3", -1, "stamp", true)]
    [InlineData("3", 0, "other", false)]
    public void HoldsFor_UntilTheListShowsANewerMessageOrOtherContent(
        string? scoutedId, int scoutedMinutesLater, string? scoutedStamp, bool holds)
    {
        // Arrange
        var mark = new EmptyChatMark(DialogKind.Private, "1", "3", LastDate, "stamp", Kyiv);

        // Act & Assert
        mark.HoldsFor(Kyiv, scoutedId, LastDate.AddMinutes(scoutedMinutesLater), scoutedStamp).Should().Be(holds);
    }

    [Fact]
    public void HoldsFor_AChatReadWithoutAnyLine_UntilTheListGivesItALastMessage()
    {
        // Arrange
        var mark = new EmptyChatMark(DialogKind.Group, "1", null, null, null, Kyiv);

        // Act & Assert
        mark.HoldsFor(Kyiv, null, null, null).Should().BeTrue();
        mark.HoldsFor(Kyiv, null, LastDate, null).Should().BeFalse();
        mark.HoldsFor(Kyiv, "1", null, null).Should().BeFalse();
    }

    [Fact]
    public void HoldsFor_UnderOtherZones_TellsANewMessageByItsIdAlone_AsItsDateIsAnotherClock()
    {
        // Arrange
        var mark = new EmptyChatMark(DialogKind.Private, "1", "3", LastDate, "stamp", Kyiv);

        // Act & Assert
        mark.HoldsFor(Tokyo, "3", LastDate.AddHours(7), "stamp").Should().BeTrue();
        mark.HoldsFor(Tokyo, "4", LastDate.AddHours(7), "stamp").Should().BeFalse();
        mark.HoldsFor(Tokyo, "3", LastDate.AddHours(7), "other").Should().BeFalse();
    }
}
